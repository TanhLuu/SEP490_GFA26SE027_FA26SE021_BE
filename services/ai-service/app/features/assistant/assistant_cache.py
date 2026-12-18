"""Persistent, version-scoped shared answers. Retention is set by the server."""
import time
from collections import OrderedDict
from dataclasses import dataclass, asdict
from datetime import timedelta
from sqlalchemy import delete, select, func, cast, Text
from sqlalchemy.dialects.postgresql import insert
from app.db.base import utc_now
from app.db.tenancy import each_scope
from app.models.shared_answer import AiSharedAnswer
from app.models import AiContextSource
from app.features.execution.schemas import ContextCitation, DocumentReadCoverage

from app.core.cache.cache_manifest import context_manifest, model_manifest
from app.features.entitlement.service import require_entitlement
from app.features.assistant.assistant_grounding import ANSWER_REVISION
from app.features.assistant.assistant_dialogue import canonical_question, folded_question
from app.features.matching.service import hash_json
from app.features.assistant.assistant_clock import association_today


@dataclass(frozen=True)
class CachedAnswer:
    content: str
    citations: tuple
    context_fingerprint: str | None
    retrieved_chunk_count: int | None
    source_backed: bool = False
    question: str = ''
    coverage: DocumentReadCoverage | None = None

    @classmethod
    def from_payload(cls, value, question):
        coverage = value.get('coverage')
        return cls(value['content'], tuple(ContextCitation(**item) for item in value['citations']),
                   value['context_fingerprint'], value['retrieved_chunk_count'],
                   value.get('source_backed', False), question or '',
                   DocumentReadCoverage(**coverage) if coverage else None)


# Phrases of an answer that reports missing information instead of a fact from the documents.
_ABSENCE = ("không được nêu", "chưa được nêu", "không nêu", "chưa nêu", "không cung cấp", "chưa cung cấp",
            "không có thông tin", "chưa có thông tin", "không đề cập", "chưa đề cập", "không tìm thấy", "không có trong tài liệu")


def absence_answer(content):
    """"Not in the documents" is often a retrieval or small-model miss; shared, it would tell every member of the
    association the same thing until it expires. Such answers are answered again rather than shared."""
    text = " ".join((content or "").casefold().split())
    return any(phrase in text for phrase in _ABSENCE)


def source_backed_answer(content, passages):
    """Every paragraph must occur verbatim in current full evidence, not a 600-char preview.

    This is deliberately stricter than the model's output validation. Generated
    interpretations and generic 'not found' replies never become durable facts.
    """
    from app.features.assistant.assistant_grounding import body
    paragraphs = [part.strip() for part in content.split('\n\n') if part.strip()]
    sources = [body(hit.content) for hit in passages]
    return bool(paragraphs and sources) and all(any(part in source for source in sources) for part in paragraphs)


def normalized_question(message: str) -> str:
    """Identity of a question for sharing a generated answer: wording that differs only by spacing, case,
    politeness or closing particles is the same question."""
    return canonical_question(message)


def stored_question(payload):
    """A shared answer is usable unless it is the marker for two different accented questions (see save)."""
    return isinstance(payload, dict) and not payload.get('ambiguous')


class AssistantAnswerCache:
    # One store per process; entries never cross tenants because the tenant is part of every key.
    _entries: "OrderedDict[str, tuple[float, CachedAnswer]]" = OrderedDict()

    def __init__(self, settings, database=None):
        self.settings = settings
        from app.core.cache.redis_cache import cache_for
        self.distributed = cache_for(database)

    @classmethod
    def clear(cls) -> None:
        cls._entries.clear()

    @property
    def enabled(self) -> bool:
        return self.settings.assistant_cache_seconds > 0

    async def fingerprint(self, session, request, message, prompt, *, fold=False) -> str | None:
        """Key of the answer to ``message``; None when it cannot be cached safely (no pinned model policy, no context).

        ``fold`` keys the accent-free form, under which an answer to an accented question is also published so the
        same question typed without accents finds it (a question without accents is already its own folded form)."""
        form = folded_question if fold else canonical_question
        entitlement = await require_entitlement(session, request.tenant_id)
        models = await model_manifest(session, entitlement, settings=self.settings)
        if models is None:
            return None
        external_source_ids = getattr(request, "external_source_ids", None)
        context = await context_manifest(session, request.tenant_id, request.source_types, external_source_ids, document_level=True)
        if context is None:
            return None
        fingerprint = hash_json(dict(
            answer_revision=ANSWER_REVISION,
            as_of_date=association_today(),
            tenant=str(request.tenant_id), question=form(message),
            policy_fingerprint=getattr(self.settings, 'runtime_settings_fingerprint', None),
            temperature=self.settings.assistant_temperature,
            retrieval_query=form(request.retrieval_query), top_k=request.top_k or self.settings.rag_default_top_k,
            source_types=sorted(set(request.source_types or ())), external_source_ids=sorted(set(external_source_ids or ())),
            association_document_ids=sorted(set(request.association_document_ids or ())),
            selected_documents=list(getattr(request, 'document_selection_ids', None) or ()),
            prompt=dict(key=prompt.key, version=prompt.version, instruction=hash_json(prompt.instruction)),
            retrieval=dict(context_chars=self.settings.rag_max_context_chars, pool=self.settings.rag_candidate_pool_size,
                bundle_revision=3, max_top_k=self.settings.rag_max_top_k,
                semantic_min_score=self.settings.rag_semantic_min_score),
            output=dict(max_chars=min(self.settings.assistant_max_output_chars, self.settings.conversation_message_max_chars),
                read_calls=self.settings.document_read_max_calls, read_chunks=self.settings.document_read_max_chunks,
                read_output=self.settings.document_read_output_tokens, citations=self.settings.document_read_max_citations,
                tokens=self.settings.assistant_max_output_tokens, summary_tokens=self.settings.assistant_summary_max_output_tokens,
                context_chars=self.settings.assistant_context_max_chars, history_chars=self.settings.assistant_history_max_chars),
            context=context, models=models['models'], policy=models['policy']))
        distributed = self.distributed
        if distributed is not None:
            ticket = await distributed.ticket(request.tenant_id, 'answer', fingerprint)
            if ticket is not None:
                return hash_json([fingerprint, ticket.key])
        return fingerprint

    async def load(self, database, key, tenant, *, question=None):
        if key is None or not self.enabled:
            return None
        from app.core.cache.redis_cache import cache_for
        distributed = cache_for(database)
        if distributed is not None and distributed.usable:
            return await self._distributed_load(database, distributed, key, tenant, question)
        async with database.sessions() as session:
            row = await session.scalar(select(AiSharedAnswer).where(AiSharedAnswer.key == key,
                AiSharedAnswer.tenant_id == tenant, AiSharedAnswer.expires_at > utc_now()))
            if row is None:
                return None
            value = row.payload
            if not stored_question(value):
                return None
            # Always inspect the persistent row. Another process may have replaced
            # this canonical key with a differently worded, short-lived synthesis.
            if question is not None and not value.get('source_backed', False) and value.get(
                    'question_fingerprint') != hash_json(normalized_question(question)):
                return None
            cached = self.get(key)
            if (cached is not None and cached.content == value['content']
                    and cached.context_fingerprint == value['context_fingerprint']
                    and cached.retrieved_chunk_count == value['retrieved_chunk_count']
                    and (asdict(cached.coverage) if cached.coverage else None) == value.get('coverage')
                    and cached.source_backed == value.get('source_backed', False)
                    and [asdict(item) for item in cached.citations] == value['citations']):
                return cached
            # Do not extend persistent TTL in L1. In particular, a second process
            # loading an almost expired entry must not grant it a fresh full TTL.
            answer = CachedAnswer.from_payload(value, question)
            remaining = max(0, (row.expires_at - utc_now()).total_seconds())
            self._entries[key] = (time.monotonic() + min(remaining, self.settings.assistant_cache_seconds), answer)
            self._trim()
            return answer

    async def _distributed_load(self, database, distributed, key, tenant, question):
        # Check the authoritative expiry and payload revision without transferring the
        # potentially large JSON payload on every hit. Purge/reset/replacement remains visible.
        async with database.sessions() as session:
            row = (await session.execute(select(AiSharedAnswer.expires_at,
                func.md5(cast(AiSharedAnswer.payload, Text)).label('revision')).where(
                AiSharedAnswer.key == key, AiSharedAnswer.tenant_id == tenant,
                AiSharedAnswer.expires_at > utc_now()))).first()
            if row is None:
                return None
            ticket = await distributed.ticket(tenant, 'answer', [key, row.revision, row.expires_at])
            value = await distributed.get(ticket)
            if not isinstance(value, dict):
                value = await session.scalar(select(AiSharedAnswer.payload).where(AiSharedAnswer.key == key,
                    AiSharedAnswer.tenant_id == tenant, AiSharedAnswer.expires_at == row.expires_at,
                    func.md5(cast(AiSharedAnswer.payload, Text)) == row.revision))
                if value is None:
                    return None
                await distributed.put(ticket, value, min(self.settings.assistant_cache_seconds,
                    max(0, (row.expires_at - utc_now()).total_seconds())))
            if not stored_question(value):
                return None
            if question is not None and not value.get('source_backed', False) and value.get(
                    'question_fingerprint') != hash_json(normalized_question(question)):
                return None
            try:
                return CachedAnswer.from_payload(value, question)
            except (KeyError, TypeError, ValueError):
                return None

    async def save(self, database, key, tenant, answer, *, verify=None, folded=False):
        """``folded`` publishes the accent-free alias of an accented question. If two different accented questions
        fold to the same alias ("bán"/"bạn"), the alias becomes an ambiguity marker and is never served."""
        if key is None or not self.enabled:
            return
        async with database.sessions.begin() as session:
            # Same source rows as upload/deactivate/purge: either this insert commits
            # first and purge removes it, or the changed manifest rejects publication.
            await session.execute(select(AiContextSource.id).where(AiContextSource.tenant_id == tenant)
                .order_by(AiContextSource.id).with_for_update(read=True))
            if verify is not None and await verify(session) != key:
                return
            # Bound storage by removing expired entries and limiting entries per tenant.
            expired = select(AiSharedAnswer.key).where(AiSharedAnswer.expires_at <= utc_now()).limit(128)
            await session.execute(delete(AiSharedAnswer).where(AiSharedAnswer.key.in_(expired)))
            excess = select(AiSharedAnswer.key).where(AiSharedAnswer.tenant_id == tenant).order_by(
                AiSharedAnswer.expires_at.desc()).offset(self.settings.assistant_cache_max_entries - 1)
            await session.execute(delete(AiSharedAnswer).where(AiSharedAnswer.key.in_(excess)))
            origin = hash_json(normalized_question(answer.question))
            payload = dict(content=answer.content, citations=[asdict(item) for item in answer.citations],
                context_fingerprint=answer.context_fingerprint, retrieved_chunk_count=answer.retrieved_chunk_count,
                coverage=asdict(answer.coverage) if answer.coverage else None,
                source_backed=answer.source_backed, origin=origin,
                question_fingerprint=hash_json(folded_question(answer.question)) if folded else origin)
            if folded:
                existing = await session.scalar(select(AiSharedAnswer.payload).where(AiSharedAnswer.key == key,
                    AiSharedAnswer.tenant_id == tenant, AiSharedAnswer.expires_at > utc_now()))
                if isinstance(existing, dict) and not existing.get('folded'):
                    return  # The unaccented question has its own answer; an alias never replaces it.
                # An alias already written for a different accented question: serve neither.
                if isinstance(existing, dict) and (existing.get('ambiguous') or existing.get('origin') not in (None, origin)):
                    payload = dict(ambiguous=True, folded=True)
                else:
                    payload['folded'] = True
            statement = insert(AiSharedAnswer).values(key=key, tenant_id=tenant, payload=payload,
                expires_at=utc_now() + timedelta(seconds=self.settings.assistant_cache_seconds))
            await session.execute(statement.on_conflict_do_update(index_elements=[AiSharedAnswer.key],
                set_={'payload': statement.excluded.payload, 'expires_at': statement.excluded.expires_at}))
        if stored_question(payload):
            self.put(key, answer)
        else:
            self._entries.pop(key, None)


    @staticmethod
    async def expire(database):
        async with database.sessions.begin() as session:
            keys = select(AiSharedAnswer.key).where(AiSharedAnswer.expires_at <= utc_now()).limit(1000)
            await session.execute(delete(AiSharedAnswer).where(AiSharedAnswer.key.in_(keys)))


    def get(self, key: str | None) -> CachedAnswer | None:
        if key is None or not self.enabled:
            return None
        entry = self._entries.get(key)
        if entry is None:
            return None
        expires, answer = entry
        if expires <= time.monotonic():
            self._entries.pop(key, None)
            return None
        return answer

    def put(self, key: str | None, answer: CachedAnswer) -> None:
        if key is None or not self.enabled:
            return
        # The original expiry is kept on reuse; reads never extend an entry's life.
        self._entries[key] = (time.monotonic() + self.settings.assistant_cache_seconds, answer)
        self._entries.move_to_end(key)
        self._trim()

    def _trim(self):
        while len(self._entries) > self.settings.assistant_cache_max_entries:
            self._entries.popitem(last=False)


async def answer_cache_expiry_loop(database):
    import asyncio
    while True:
        await asyncio.sleep(60)
        try:
            await each_scope(database, lambda: AssistantAnswerCache.expire(database), lambda tenant: None)
            now = time.monotonic()
            for key, (expires, _) in list(AssistantAnswerCache._entries.items()):
                if expires <= now:
                    AssistantAnswerCache._entries.pop(key, None)
        except asyncio.CancelledError:
            raise
        except Exception:
            pass  # TTL reads reject expired rows; cleanup retries next minute.
