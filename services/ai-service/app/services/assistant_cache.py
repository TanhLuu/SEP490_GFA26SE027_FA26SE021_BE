"""Answers to the opening question of a conversation, reused while nothing they were built from has changed.

Many members open a chat with the same question ("Phí hội viên bao nhiêu?"). The answer depends only on the question,
the association's usable documents, the prompt and the package's model policy, so it is kept in this process for a
short time and returned without retrieval or a provider call. Later turns depend on conversation history and are never
cached. Entries hold the validated answer and its citations; prompts and credentials are not stored.
"""
import re
import time
from collections import OrderedDict
from dataclasses import dataclass

from app.services.cache_manifest import context_manifest, model_manifest
from app.services.entitlement import require_entitlement
from app.services.recommendation_service import hash_json


@dataclass(frozen=True)
class CachedAnswer:
    content: str
    citations: tuple
    context_fingerprint: str | None
    retrieved_chunk_count: int | None


def normalized_question(message: str) -> str:
    return re.sub(r"\s+", " ", message).strip().casefold()


class AssistantAnswerCache:
    # One store per process; entries never cross tenants because the tenant is part of every key.
    _entries: "OrderedDict[str, tuple[float, CachedAnswer]]" = OrderedDict()

    def __init__(self, settings):
        self.settings = settings

    @property
    def enabled(self) -> bool:
        return self.settings.assistant_cache_seconds > 0

    async def fingerprint(self, session, request, message, prompt) -> str | None:
        """Key of the answer to ``message``; None when it cannot be cached safely (no pinned model policy, no context)."""
        entitlement = await require_entitlement(session, request.tenant_id)
        models = await model_manifest(session, entitlement)
        if models is None:
            return None
        external_source_ids = getattr(request, "external_source_ids", None)
        context = await context_manifest(session, request.tenant_id, request.source_types, external_source_ids)
        if context is None:
            return None
        return hash_json(dict(
            tenant=str(request.tenant_id), question=normalized_question(message),
            retrieval_query=normalized_question(request.retrieval_query), top_k=request.top_k or self.settings.rag_default_top_k,
            source_types=sorted(set(request.source_types or ())), external_source_ids=sorted(set(external_source_ids or ())),
            association_document_ids=sorted(set(request.association_document_ids or ())),
            prompt=dict(key=prompt.key, version=prompt.version, instruction=hash_json(prompt.instruction)),
            retrieval=dict(context_chars=self.settings.rag_max_context_chars, pool=self.settings.rag_candidate_pool_size,
                semantic_min_score=self.settings.rag_semantic_min_score),
            output=dict(max_chars=min(self.settings.assistant_max_output_chars, self.settings.conversation_message_max_chars)),
            context=context, models=models['models'], policy=models['policy']))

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
        while len(self._entries) > self.settings.assistant_cache_max_entries:
            self._entries.popitem(last=False)
