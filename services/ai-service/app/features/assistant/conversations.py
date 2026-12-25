"""Tenant/service/actor-scoped memory with bounded understanding and source-backed answers."""
import asyncio
import hashlib
import json
import logging
import re
from contextlib import asynccontextmanager
from dataclasses import replace
from datetime import timedelta

from uuid import UUID, uuid4

from sqlalchemy import func, select, text
from sqlalchemy.exc import IntegrityError, SQLAlchemyError

from app.db.base import utc_now
from app.models import AiConversation, AiConversationMessage, AiExecution, AiContextSource
from app.features.assistant.assistant_policy import DOCUMENT_PROMPT
from app.features.knowledge.schemas import GroundedExecutionRequest
from app.features.execution.schemas import ExecutionResult, Message
from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.output_validation import AssistantOutputValidator
from app.features.execution.output_validation import evidence_numbers
from app.features.assistant.assistant_cache import AssistantAnswerCache, CachedAnswer, absence_answer, source_backed_answer
from app.features.assistant.assistant_evidence import output_token_limit, independent_question, needs_previous_context
from app.features.assistant.assistant_dialogue import has_accents
from app.features.entitlement.service import require_entitlement
from app.db.tenant_lock import lock_tenant
from app.features.assistant.assistant_turn import (_clip, role_question,
    turn_metadata, planning_command)
from app.features.assistant.assistant_planner import parse_plan, TurnPlan, planner_payload, normalized_phrase
from app.features.assistant.planner_contract import planning_prompt, PLAN_SCHEMA, QueryPlanValidator, verbatim_query_plan
from app.features.assistant.intent_router import decide, explicit_personal_lookup, unresolved_detail_request
from app.features.assistant.document_operations import OPERATION_PROMPT, OPERATION_VALIDATOR, operation_messages
from app.features.assistant.assistant_reply import reply_prompt
from app.features.assistant.assistant_query_translation import english_search_hint
from app.features.assistant.assistant_scope import document_choices, scope_response
from app.features.assistant.assistant_social import social_act
from app.features.assistant.assistant_documents import (planning_documents,
    selected_documents, explicit_document_choice, reference_documents,all_documents_requested,overview_plan)
from app.features.assistant.assistant_language import language_instruction, generation_question, retrieval_queries
from app.core.vietnamese_policy import DOCUMENT_CODE, is_vietnamese_prose
from app.features.assistant.table_evidence import list_request, role_followup, roster_request
from app.features.assistant.lookup_evidence import numbered_explanation, duration_pair, direct_fact_question, field_question, inventory_subject, selected_fact_question, standalone_lookup
from app.features.assistant.reference_evidence import reference_request, table_followup, table_request
from app.features.assistant.assistant_topic import citation_records, public_citation, stored_coverage
from app.features.assistant.document_workflow import read_documents
from app.features.assistant.location_measures import comparison
from app.features.assistant.requested_fact import requested_fact
from app.features.assistant.bilingual_fields import field_lookup
from app.features.assistant.compound_evidence import multipart, paired_fields
from app.features.assistant.document_reading import verify_hits
from app.features.assistant.people_followup import people_followup
from app.features.assistant.question_focus import expand_question, recalled_field, resolve_focus
from app.features.assistant.document_sections import SectionClarification, section_request
from app.features.assistant.policy_evidence import current_event_question, policy_question


def lock_key(identity):
    # Fixed cross-replica 64-bit key; a hash collision only serializes unrelated
    # conversations, never grants access. No Python process-randomized hash().
    return int.from_bytes(hashlib.sha256(identity.bytes).digest()[:8], "big", signed=True)


class ConversationService:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    @asynccontextmanager
    async def serialized(self, identity, *, timeout=None):
        if self.database.conversation_locks is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        connection = None
        try:
            connection = await self.database.conversation_locks.connect()
            async with asyncio.timeout(timeout or self.settings.conversation_lock_timeout_seconds):
                while True:
                    acquired = await connection.scalar(text("SELECT pg_try_advisory_lock(:key)"), {"key": lock_key(identity)})
                    await connection.commit()  # No idle/open transaction across network.
                    if acquired:
                        break
                    await asyncio.sleep(.025)
            # Boundary: ownership/lifecycle, replay, history, fresh retrieval,
            # provider call and atomic success persistence. Deactivation shares it.
            yield
        except TimeoutError:
            raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT) from None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
        finally:
            if connection is not None:
                # NullPool closes the physical PostgreSQL session, releasing ALL
                # session locks even on failure/cancellation, not into a pool.
                await asyncio.shield(connection.close())

    async def owned(self, session, identity, tenant, subject, actor, *, usable=True, row_lock=False):
        statement = select(AiConversation).where(AiConversation.id == identity,
            AiConversation.tenant_id == tenant, AiConversation.owner_service_subject == subject,
            AiConversation.external_actor_id == actor)
        if row_lock:
            statement = statement.with_for_update()
        conversation = await session.scalar(statement)
        if conversation is None:
            raise ExecutionError(ErrorCode.CONVERSATION_NOT_FOUND)
        if usable:
            if not conversation.is_active:
                raise ExecutionError(ErrorCode.CONVERSATION_INACTIVE)
            if conversation.expires_at <= utc_now():
                raise ExecutionError(ErrorCode.CONVERSATION_EXPIRED)
        return conversation

    async def reuse(self, request, subject, message, prompt, fingerprint, cached, expected_count=0, resolution_kind='EVIDENCE', verify_source=None, coverage=None):
        """Records a cached or evidence-only answer and both messages in one commit, without calling the model.

        Returns None when another turn landed first or the idempotency key was claimed meanwhile; the caller then takes
        the normal path, which resolves both cases."""
        identity, now = uuid4(), utc_now()
        try:
            async with self.database.sessions.begin() as session:
                # Same admission order as a provider execution, without calling the model.
                await lock_tenant(session, request.tenant_id)
                await require_entitlement(session, request.tenant_id)
                if verify_source is not None:
                    await session.execute(select(AiContextSource.id).where(AiContextSource.tenant_id == request.tenant_id)
                        .order_by(AiContextSource.id).with_for_update(read=True))
                    if not await verify_source(session):
                        return None
                conversation = None
                if request.conversation_id is not None:
                    conversation = await self.owned(session, request.conversation_id, request.tenant_id,
                        subject, request.external_actor_id, row_lock=True)
                    if await session.scalar(select(func.count()).select_from(AiConversationMessage).where(
                            AiConversationMessage.conversation_id == conversation.id)) != expected_count:
                        return None
                session.add(AiExecution(id=identity, tenant_id=request.tenant_id, capability=prompt.key,
                    correlation_id=request.correlation_id, idempotency_key=request.idempotency_key,
                    request_fingerprint=fingerprint if request.idempotency_key is not None else None,
                    context_fingerprint=cached.context_fingerprint, retrieved_chunk_count=cached.retrieved_chunk_count,
                    prompt_key=prompt.key, prompt_version=prompt.version, status="SUCCEEDED", started_at=now,
                    completed_at=now,
                    resolution_kind=resolution_kind))
                await session.flush()
                if conversation is not None:
                    for offset, role, value in ((1, "USER", message), (2, "ASSISTANT", cached.content)):
                        session.add(AiConversationMessage(conversation_id=conversation.id, sequence_number=expected_count + offset,
                            role=role, content=value, content_sha256=hashlib.sha256(value.encode()).hexdigest(), execution_id=identity,
                            citations=citation_records(cached.citations,cached.content,coverage=coverage) if role == "ASSISTANT" else []))
                    conversation.updated_at = now
        except IntegrityError:
            return None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
        return ExecutionResult(identity, "SUCCEEDED", content=cached.content, retrieved_chunk_count=cached.retrieved_chunk_count,
            history_message_count_used=0, citations=cached.citations, read_coverage=coverage)

    async def create(self, tenant, subject, actor, expires_at=None):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        if not re.fullmatch(r"[A-Za-z0-9._:-]{1,128}", actor) or not re.fullmatch(r"[A-Za-z0-9._:-]{1,128}", subject):
            raise ExecutionError(ErrorCode.CONVERSATION_INVALID_INPUT)
        now = utc_now()
        maximum = now + timedelta(days=self.settings.conversation_default_ttl_days)
        if expires_at is not None and (expires_at.tzinfo is None or not now < expires_at <= maximum):
            raise ExecutionError(ErrorCode.CONVERSATION_INVALID_INPUT)
        try:
            async with self.database.sessions.begin() as session:
                from app.features.entitlement.service import require_entitlement
                await require_entitlement(session, tenant)
                conversation = AiConversation(tenant_id=tenant, owner_service_subject=subject,
                    external_actor_id=actor, expires_at=expires_at or maximum, created_at=now, updated_at=now)
                session.add(conversation)
                await session.flush()
                return {"conversation_id": conversation.id, "tenant_id": tenant, "external_actor_id": actor,
                    "created_at": now, "expires_at": conversation.expires_at, "is_active": True}
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

    async def deactivate(self, identity, tenant, subject, actor):
        async with self.serialized(identity):
            async with self.database.sessions.begin() as session:
                conversation = await self.owned(session, identity, tenant, subject, actor, usable=False, row_lock=True)
                if conversation.is_active:
                    conversation.is_active = False
                    conversation.updated_at = utc_now()

    async def answer(self, request, subject, message, grounded):
        if subject is None or request.external_actor_id is None:
            raise ExecutionError(ErrorCode.CONVERSATION_INVALID_INPUT)
        if len(message) > self.settings.conversation_message_max_chars:
            raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE)
        prompt = DOCUMENT_PROMPT
        # Stable logical request identity, intentionally excludes mutable history,
        # current DB templates/model/context and correlation ID. Existing stateless
        # replay keeps its original full-context fingerprint behavior.
        logical = request.model_dump(mode="json", exclude={"correlation_id", "idempotency_key", "user_message", "no_evidence_message", "association_document_ids"})
        if request.document_selection_ids is None: logical.pop('document_selection_ids',None)
        logical.update(subject=subject, user_message=message, prompt_key=prompt.key, prompt_version=prompt.version)
        fingerprint = hashlib.sha256(json.dumps(logical, sort_keys=True, separators=(",", ":")).encode()).hexdigest()
        async with self.serialized(request.conversation_id):
            async with self.database.sessions() as session:
                await self.owned(session, request.conversation_id, request.tenant_id, subject, request.external_actor_id)
                if request.idempotency_key is not None:
                    old = await session.scalar(select(AiExecution).where(AiExecution.tenant_id == request.tenant_id,
                        AiExecution.capability == prompt.key, AiExecution.idempotency_key == request.idempotency_key))
                    if old is not None:
                        if old.request_fingerprint != fingerprint:
                            raise ExecutionError(ErrorCode.IDEMPOTENCY_CONFLICT)
                        saved = await session.scalar(select(AiConversationMessage).where(
                            AiConversationMessage.conversation_id == request.conversation_id,
                            AiConversationMessage.execution_id == old.id,
                            AiConversationMessage.role == "ASSISTANT")) if old.status == "SUCCEEDED" else None
                        return ExecutionResult(old.id, old.status, duplicate=True,
                            content=saved.content if saved is not None else None,
                            error_code=old.error_code, retrieved_chunk_count=old.retrieved_chunk_count,
                            no_evidence=old.resolution_kind == 'NO_EVIDENCE',
                            read_coverage=stored_coverage(saved.citations or []) if saved else None,
                            history_message_count_used=0, citations=tuple(public_citation(item) for item in (saved.citations or [])) if saved else ())
                count = await session.scalar(select(func.count()).select_from(AiConversationMessage).where(
                    AiConversationMessage.conversation_id == request.conversation_id))
                if count + 2 > self.settings.conversation_max_messages:
                    raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_LIMIT_REACHED)
                from app.features.assistant.conversation_history_cache import load_history
                history = await load_history(self.database, self.settings, session, request, subject, count, True)
            return await self._semantic_turn(request, subject, message, grounded,
                                             prompt, fingerprint, count, history)

    async def semantic_stateless(self, request, subject, message, grounded):
        """Same turn semantics for legacy callers without a conversation; metadata-only replay."""
        if request.idempotency_key is not None:
            identity = UUID(bytes=hashlib.sha256(('stateless:' + str(request.tenant_id) + ':' +
                str(subject) + ':' + request.idempotency_key).encode()).digest()[:16])
            async with self.serialized(identity, timeout=self.settings.document_workflow_timeout_seconds + 5):
                return await self._semantic_stateless(request, subject, message, grounded)
        return await self._semantic_stateless(request, subject, message, grounded)

    async def _semantic_stateless(self, request, subject, message, grounded):
        prompt = DOCUMENT_PROMPT
        logical = request.model_dump(mode='json', exclude={'correlation_id', 'idempotency_key',
            'no_evidence_message', 'association_document_ids'})
        if request.document_selection_ids is None: logical.pop('document_selection_ids',None)
        logical.update(subject=subject, prompt_version=prompt.version)
        fingerprint = hashlib.sha256(json.dumps(logical, sort_keys=True, separators=(',', ':')).encode()).hexdigest()
        if request.idempotency_key is not None:
            async with self.database.sessions() as session:
                old = await session.scalar(select(AiExecution).where(AiExecution.tenant_id == request.tenant_id,
                    AiExecution.capability == prompt.key, AiExecution.idempotency_key == request.idempotency_key))
                if old is not None:
                    if old.request_fingerprint != fingerprint:
                        raise ExecutionError(ErrorCode.IDEMPOTENCY_CONFLICT)
                    return ExecutionResult(old.id, old.status, duplicate=True,
                        error_code=old.error_code, no_evidence=old.resolution_kind == 'NO_EVIDENCE')
        return await self._semantic_run(request, subject, message, grounded, prompt,
                                        fingerprint, 0, [], None, None)

    async def _missing_turn(self, request, subject, message, prompt, fingerprint, count, verify_source=None):
        notice = request.no_evidence_message if is_vietnamese_prose(request.no_evidence_message) else 'Chưa tìm thấy thông tin phù hợp trong tài liệu được phép đọc.'
        text = AssistantOutputValidator(self.settings.assistant_max_output_chars,allow_english=True).validate(notice)
        result = await self.reuse(request, subject, message, prompt, fingerprint,
            CachedAnswer(text, (), None, 0), expected_count=count, resolution_kind='NO_EVIDENCE', verify_source=verify_source)
        return replace(result, no_evidence=True) if result is not None else None

    async def _semantic_turn(self, request, subject, message, grounded, prompt,
                             fingerprint, count, history):
        cache = AssistantAnswerCache(self.settings, self.database)
        key = None
        # Only a first turn can safely reuse an answer before semantic planning.
        # Later terse requests can omit a subject without using a demonstrative.
        if not history and independent_question(message) and cache.enabled:
            async with self.database.sessions() as session:
                key = await cache.fingerprint(session, request, message, prompt)
        if key:
            # A missing answer is never cached. Only callers already waiting on
            # this exact first turn can share its check, not its text or execution.
            pending = self.database.pending_document_checks
            token = (key, message, request.retrieval_query)
            signal = pending.get(token)
            leader = signal is None
            if leader:
                signal = pending[token] = asyncio.get_running_loop().create_future()
            try:
                if not leader and await asyncio.shield(signal) and request.no_evidence_message:
                    result = await self._missing_turn(request, subject, message, prompt, fingerprint, count,
                        verify_source=lambda session: self._cache_still_current(cache, session, key, request, message, prompt))
                    if result is not None:
                        return result
                # Followers can read committed answers concurrently. Only cache misses
                # compete for the cross-worker generation lock. Revalidate before saving.
                if not leader:
                    reused = await self._reuse_cached(request, subject, message, prompt, fingerprint, count, cache, key)
                    if reused is not None:
                        return reused
                shared_lock = UUID(bytes=hashlib.sha256(('answer:' + key).encode()).digest()[:16])
                async with self.serialized(shared_lock, timeout=self.settings.document_workflow_timeout_seconds + 5):
                    result = await self._semantic_run(request, subject, message, grounded, prompt,
                                                      fingerprint, count, history, cache, key)
                if leader:
                    signal.set_result(result.no_evidence)
                return result
            finally:
                if leader:
                    pending.pop(token, None)
                    if not signal.done():
                        signal.set_result(False)
        return await self._semantic_run(request, subject, message, grounded, prompt,
                                        fingerprint, count, history, cache, None)

    async def _reuse_cached(self, request, subject, message, prompt, fingerprint, count, cache, key):
        cached = await cache.load(self.database, key, request.tenant_id, question=message)
        if cached is None:
            return None
        result = await self.reuse(request, subject, message, prompt, fingerprint, cached,
            expected_count=count, resolution_kind='CACHE', coverage=cached.coverage,
            verify_source=lambda session: self._cache_still_current(cache, session, key, request, message, prompt))
        return replace(result, history_message_count_used=0) if result is not None else None

    async def _semantic_run(self, request, subject, message, grounded, prompt,
                            fingerprint, count, history, cache, key):
        command, history_count, _, state = planning_command(request, message, self.settings, history)
        # Only independent questions receive a key. This cache contains
        # document-only answers; social replies never publish here.
        if key and not history:
            async with self.database.sessions() as session:
                if await cache.fingerprint(session, request, message, prompt) != key:
                    key = None
            if key:
                reused = await self._reuse_cached(request, subject, message, prompt, fingerprint, count, cache, key)
                if reused is not None:
                    return reused
        # A short request can omit its subject (e.g. a language switch). Do not
        # load OR publish shared answers when this conversation has history.
        if history: key=None
        # Keep bounded, source-backed discourse state for polite requests and
        # follow-ups. Fresh retrieval remains the only factual evidence.
        command,state=await planning_documents(grounded,request,command,state)
        context = json.loads(state)['state']
        # A new department needs the same role but fresh evidence in the current selection.
        resolved_role = role_question(message, context) if len(request.document_selection_ids or ()) == 1 else None
        documents = context.get('documents', [])
        expanded = expand_question(message)
        # "Còn số điện thoại thì sao" after "email của Sơn": whom and what come from the conversation, not from a model's guess.
        about_person = await people_followup(grounded, request, message, history) if not context.get('pending_question') else None
        focused, clarification = (about_person, None) if about_person else await resolve_focus(grounded, request, expanded, history, context)
        if clarification:
            result = await self.reuse(request, subject, message, reply_prompt('ASK_CLARIFICATION', None), fingerprint,
                CachedAnswer(clarification, (), None, 0), expected_count=count, resolution_kind='EVIDENCE')
            if result is None:
                raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
            return replace(result, history_message_count_used=history_count)
        explicit_choice = explicit_document_choice(state, documents) if not focused else None
        used_reference = bool(context.get('grounded_reference')) and needs_previous_context(message)
        previous_documents = reference_documents(state, documents) if used_reference else ()
        # A short "còn … thì sao?" can refer to another subject. Only use
        # the last cited field inside a single, still-authorized document.
        recalled = resolved_cell = None
        scope = tuple(request.document_selection_ids or previous_documents)
        if len(scope) == 1 and not context.get('pending_question'):
            if history_count and not explicit_choice and not focused:
                current = next((d for d in documents if d['document_id'] == scope[0]), None)
                recalled = recalled_field(message, history, current)
            if scope == tuple(previous_documents):
                resolved_cell = table_followup(message, context.get('topic_hint'))
        expired_reference = (used_reference and bool(context['grounded_reference'].get('document_ids'))
            and not previous_documents and not explicit_choice and not all_documents_requested(message))
        # A whole-message greeting/thanks/goodbye needs no planner call; small models misread casual forms
        # ("lô", "rồi") as out-of-scope. While the assistant awaits an answer, "rồi"/"ok" may answer it.
        courtesy=None if json.loads(state)['state'].get('pending_question') else social_act(message)
        overview = overview_plan(state, request.document_selection_ids)
        if explicit_personal_lookup(message):
            plan, planning = TurnPlan('OUT_OF_SCOPE'), ExecutionResult(None, 'SUCCEEDED')
        elif recalled:
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message, document_scope='SEARCH')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif (not focused and not explicit_choice and not resolved_cell and not resolved_role
              and not expired_reference and not context.get('pending_question')
              and len(scope) == 1 and scope == tuple(previous_documents)
              and paired_fields(message)):
            # Use the authorized document as the reference, then locate the new facts afresh.
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message, document_scope='SEARCH')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif (not focused and request.document_selection_ids and not used_reference
              and (not history or not explicit_choice) and not context.get('pending_question')
              and (multipart(message) or field_lookup(message))):
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message,
                            operation='SUMMARIZE_DOCUMENT' if 'tóm tắt' in message.casefold() else 'ANSWER')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif not used_reference and not context.get('pending_question') and (
                comparison(message) or (not history and not focused and (requested_fact(message) or duration_pair(message)))):
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message,
                            operation='COMPARE' if comparison(message) else 'ANSWER')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif focused or (expanded != message and not history and (standalone_lookup(expanded) or field_question(expanded))):
            query = focused or expanded
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (query,), subject=query, document_scope='SEARCH' if about_person else 'ALL')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif expired_reference:
            plan, planning = TurnPlan('ASK_CLARIFICATION'), ExecutionResult(None, 'SUCCEEDED')
        elif resolved_cell:
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (resolved_cell,), subject=resolved_cell, document_scope='SEARCH')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif resolved_role:
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (resolved_role,), subject=resolved_role, document_scope='SEARCH')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif (not history and not used_reference and not context.get('pending_question')
              and len(documents) == 1 and numbered_explanation(message)):
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message, operation='EXPLAIN')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif overview is not None:
            plan,planning=overview,ExecutionResult(None,'SUCCEEDED')
        elif (len(documents) == 1 and not used_reference and not context.get('pending_question')
              and (direct_fact_question(message) or inventory_subject(message)
                   or (not history and request.document_selection_ids and selected_fact_question(message)) or (
                  normalized_phrase(message).startswith('noi dung ') and section_request(message)))):
            # Both operation and document are explicit. Preserve the original lookup verbatim.
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message)
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif (documents and not used_reference and not explicit_choice and not context.get('pending_question')
              and roster_request(message)) or current_event_question(message) or (
            request.document_selection_ids and not history and (
                field_question(message) or reference_request(message) or table_request(message)
                or standalone_lookup(message))
        ) or (
            len(previous_documents) == 1 and not context.get('pending_question')
            and tuple(request.document_selection_ids or previous_documents) == tuple(previous_documents)
            and role_followup(message, context.get('topic_hint'))
        ) or (
            len(documents) == 1 and not history and (policy_question(message) is not None or list_request(message))
        ):
            # Keep the user's exact field names and explicit document selection.
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message, document_scope='SEARCH' if request.document_selection_ids else 'ALL')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif (documents and not courtesy and not focused and not explicit_choice
              and not used_reference and not context.get('pending_question') and not needs_previous_context(message)):
            # The question stands alone: nothing is left to plan, and the reader itself reports a missing answer.
            plan = TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS', (message,), subject=message,
                            document_scope='SEARCH' if request.document_selection_ids else 'ALL',
                            operation='COMPARE' if re.search(r'so sánh|đối chiếu|khác nhau', message, re.I) else 'ANSWER')
            planning = ExecutionResult(None, 'SUCCEEDED')
        elif courtesy:
            # No planner execution exists; the reply below records the turn's own execution.
            plan,planning=TurnPlan('ANSWER_DIRECTLY',social_act=courtesy),ExecutionResult(None,'SUCCEEDED')
        else:
            plan,planning=await self._understand(command, state, grounded)
        # A second planner must not overwrite the latest speech act with an old
        # topic. Reference state is already bounded and supplied to this planner.
        document_ids=selected_documents(plan,documents)
        section_lookup = section_request(message) if plan.queries else None
        if section_lookup and plan.operation == 'SUMMARIZE_DOCUMENT':
            plan = replace(plan, operation='SUMMARIZE_SECTION')
        summary=plan.operation=='SUMMARIZE_DOCUMENT'
        if plan.document_scope == 'ALL' or (plan.queries and all_documents_requested(message)):
            # The catalog is presentation-bounded; ALL still means the full
            # Company's current allowlist, never only the visible first titles.
            document_ids=tuple(request.association_document_ids or ())
        elif explicit_choice:
            document_ids=explicit_choice
        elif section_lookup and (request.document_selection_ids or not used_reference):
            # A planner's ordinal must not hide another plausible section in
            # the user's current selection.
            allowed = tuple(request.association_document_ids or ())
            document_ids = tuple(identity for identity in (request.document_selection_ids or allowed) if identity in allowed)
        elif request.document_selection_ids and (not plan.document_indices or (
            not used_reference and plan.operation in {'ANSWER', 'EXPLAIN', 'COMPARE'}
            and (' và ' in message.casefold() or DOCUMENT_CODE.search(message.upper())) and not section_lookup
        )):
            # A guessed title must not hide another part of the answer or an exact code.
            allowed = set(request.association_document_ids or ())
            document_ids = tuple(identity for identity in request.document_selection_ids if identity in allowed)
        elif used_reference and not plan.document_indices and plan.document_scope != 'ALL':
            document_ids=previous_documents or None
        elif summary and len(documents)>1 and not plan.document_indices and plan.document_scope != 'ALL':
            # A valid model ordinal alone does not prove the user selected a
            # document. Ask instead of silently choosing among several sources.
            document_ids=None
        if (summary and document_ids is None and documents) or expired_reference:
            choices=document_choices(documents)
            text=('Tài liệu của lượt trước không còn trong các nguồn được phép đọc. Bạn muốn chọn tài liệu nào?\n'
                if expired_reference else 'Bạn muốn tóm tắt tài liệu nào? Vui lòng chọn tên tài liệu:\n')+choices
            result=await self.reuse(request,subject,message,reply_prompt('ASK_CLARIFICATION',None),fingerprint,
                CachedAnswer(text,(),None,0),expected_count=count,resolution_kind='EVIDENCE')
            if result is None:raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
            return replace(turn_metadata(result,planning,history_count),citations=(),retrieved_chunk_count=0)
        logging.getLogger(__name__).info('assistant_turn_planned mode=%s operation=%s documents=%s history_messages=%s',
            plan.mode,plan.operation,len(document_ids or ()),history_count)
        if plan.mode != 'SEARCH_ASSOCIATION_DOCUMENTS':
            key = None
        if not plan.queries:
            clarification_docs=([d for d in documents if d['document_id'] in explicit_choice]
                                if explicit_choice else documents)
            fixed=scope_response(plan.mode,plan.social_act,documents=clarification_docs)
            if fixed is None:
                raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE)
            result=await self.reuse(request,subject,message,reply_prompt(plan.mode,plan.social_act),fingerprint,
                CachedAnswer(fixed,(),None,0),expected_count=count,resolution_kind='EVIDENCE')
            if result is None:
                raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
            return replace(turn_metadata(result,planning,history_count),retrieved_chunk_count=0,citations=())

        task = '\n'.join(plan.queries)
        command = GroundedExecutionRequest(**request.model_dump(exclude={
            'user_message', 'conversation_id', 'external_actor_id', 'no_evidence_message', 'retrieval_query', 'document_selection_ids'}),
            capability=prompt.key, retrieval_query=task,
            requested_max_output_tokens=output_token_limit(message, self.settings, operation=plan.operation),
            # User requests resolve reminders/follow-ups; old assistant prose
            # never enters the factual evidence or expands document authority.
            messages=(Message(role='system',content=language_instruction()),
                      Message(role='user',content=generation_question(message,task,state))))
        if document_ids is not None:
            command=command.model_copy(update={'association_document_ids':document_ids})
        try:
            # Preserve explicit literal constraints even if the rewrite omits a
            # date/amount; context resolves pronouns, not the original inputs.
            # Reintroducing the entire old/negated topic dilutes the focused
            # query. Keep only omitted literal constraints for retrieval; the
            # final generator still receives the complete original message.
            queries=[]
            for query in plan.queries:
                extra=[raw for raw in re.findall(r'\d+(?:[.,:/-]\d+)*',message)
                       if not evidence_numbers(raw) <= evidence_numbers(query)]
                queries.append(_clip(query+(' '+ ' '.join(extra) if extra else ''),2048))
            if focused:
                queries = [focused]
            else:
                queries = retrieval_queries(queries, message)
            search_hint = None
            if plan.operation == 'COMPARE' and command.association_document_ids and not comparison(expanded):
                search_hint = await english_search_hint(grounded.execution, command, queries[-1])
                if search_hint and search_hint not in queries:
                    queries.append(search_hint)
            topic_question = context.get('topic_hint') if previous_documents and not about_person else None
            answer,source_hits=await read_documents(
                grounded, command, queries, focused or resolved_cell or resolved_role or expanded, summary, operation=plan.operation,
                topic_question=topic_question, search_hint=search_hint, recalled=recalled,
                selected=bool(request.document_selection_ids))
        except SectionClarification as error:
            result = await self.reuse(request, subject, message, reply_prompt('ASK_CLARIFICATION', None), fingerprint,
                CachedAnswer(error.message, (), None, 0), expected_count=count, resolution_kind='EVIDENCE')
            if result is None:
                raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
            return replace(turn_metadata(result, planning, history_count), citations=(), retrieved_chunk_count=0)
        except ExecutionError as error:
            if error.code != ErrorCode.CONTEXT_NOT_FOUND or request.no_evidence_message is None:
                logging.getLogger(__name__).warning('assistant_turn_failed stage=documents code=%s execution=%s',
                    error.code.value, error.execution_id)
                raise
            # Persist the approved no-evidence reply so retries do not charge for
            # understanding again or leave the conversation unaware of this turn.
            result = await self._missing_turn(request, subject, message, prompt, fingerprint, count)
            if result is None:
                raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
            return turn_metadata(result, planning, history_count)
        result=await self.reuse(request,subject,message,prompt,fingerprint,
            CachedAnswer(answer.content,answer.citations,answer.context_fingerprint,answer.retrieved_chunk_count),
            expected_count=count,coverage=answer.coverage,
            verify_source=lambda session: verify_hits(session,grounded,command,source_hits))
        if result is None:
            raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
        if cache is not None and not answer.coverage.partial:
            await self._cache_answer(cache,key,request,message,prompt,
                CachedAnswer(answer.content,answer.citations,answer.context_fingerprint,answer.retrieved_chunk_count,
                    source_backed=source_backed_answer(answer.content,source_hits),question=message,coverage=answer.coverage))
        return replace(turn_metadata(result,answer.usage,history_count),read_coverage=answer.coverage)

    async def _understand(self, command, state, grounded):
        if unresolved_detail_request(state):
            return TurnPlan('ASK_CLARIFICATION'),ExecutionResult(None,'SUCCEEDED')
        # A model must not reject a document question before retrieval.
        operation = None
        try:
            operation, _ = await decide(grounded.execution, command, OPERATION_PROMPT,
                                        OPERATION_VALIDATOR, operation_messages(state))
            # Intent is already resolved without catalog/old assistant factual prose.
            # This last child call only rewrites the question and selects sources.
            # Final-turn replay is handled before this method. Child execution metadata
            # does not retain plan text, so a failed turn must be allowed to recompute it.
            command=command.model_copy(update={'idempotency_key':None,'messages':(*command.messages[:-1],
                Message(role='user',content=planner_payload(state,operation)))})
            planning = await grounded.execution.execute(command, prompt=planning_prompt(state),
                response_schema=PLAN_SCHEMA,
                validator=QueryPlanValidator(operation,frozenset(evidence_numbers(state)),state),
                repair_invalid_output=True)
            if planning.duplicate:
                if planning.status in {'SUCCEEDED','FAILED'}:
                    # Metadata-only child replay cannot recover a validated intent.
                    fallback=verbatim_query_plan(state,operation)
                    if fallback is not None:return fallback,replace(planning,output_repaired=True)
                raise ExecutionError(ErrorCode.UNAVAILABLE, planning.execution_id)
            plan=parse_plan(planning.content)
            if plan.mode=='ASK_CLARIFICATION':
                # Scope and operation were already understood. A standalone question
                # can search its own words without guessing a missing referent.
                fallback=verbatim_query_plan(state,operation)
                if fallback is not None:plan=fallback
        except ExecutionError as invalid:
            fallback=(verbatim_query_plan(state,operation) if operation is not None else None)
            if invalid.code not in {ErrorCode.ASSISTANT_INVALID_RESPONSE,ErrorCode.OUTPUT_TRUNCATED} or fallback is None:
                # A provider/JSON failure is a technical error, not proof that the user was unclear.
                raise
            logging.getLogger(__name__).warning('assistant_query_plan_fallback code=%s',invalid.code.value)
            plan=fallback
            planning=ExecutionResult(invalid.execution_id,'FAILED',output_repaired=True)
        return plan, planning

    async def _cache_answer(self, cache, key, request, message, prompt, answer):
        if key is None or absence_answer(answer.content):
            return
        try:
            async with self.database.sessions() as session:
                current = await cache.fingerprint(session, request, message, prompt)
            if current == key:
                await cache.save(self.database, key, request.tenant_id, answer,
                    verify=lambda session: cache.fingerprint(session, request, message, prompt))
                if has_accents(message):
                    # The same question typed without accents ("phi hoi vien bao nhieu") finds this answer.
                    async with self.database.sessions() as session:
                        alias = await cache.fingerprint(session, request, message, prompt, fold=True)
                    if alias and alias != key:
                        await cache.save(self.database, alias, request.tenant_id, answer, folded=True,
                            verify=lambda session: cache.fingerprint(session, request, message, prompt, fold=True))
        except SQLAlchemyError:
            # Cache is optional; never turn an already committed successful turn into a failed request.
            pass

    @staticmethod
    async def _cache_still_current(cache, session, key, request, message, prompt):
        return await cache.fingerprint(session, request, message, prompt) == key
