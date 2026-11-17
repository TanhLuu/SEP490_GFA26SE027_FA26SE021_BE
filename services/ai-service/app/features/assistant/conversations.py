"""Tenant/service/actor-scoped, finite conversation memory with no automatic retry."""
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
from app.prompts.registry import PROMPTS
from app.features.knowledge.schemas import GroundedExecutionRequest
from app.features.execution.schemas import ExecutionResult, Message
from app.features.execution.advisory_support import data_block
from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.output_validation import AssistantOutputValidator, EvidenceBoundOutputValidator
from app.features.execution.output_validation import evidence_numbers
from app.features.assistant.assistant_cache import AssistantAnswerCache, CachedAnswer, absence_answer, source_backed_answer
from app.features.assistant.assistant_evidence import output_token_limit, followup_query, contextual_message, needs_previous_context, independent_question, verbatim_answer, insufficient_answer, extractive_summary
from app.features.assistant.assistant_grounding import factual_answer, scope_answer, composite_answer
from app.features.assistant.assistant_dialogue import bounded_history, dialogue_route, dialogue_command, has_accents, rewrite_request, short_reply
from app.features.assistant.assistant_memory import fresh_previous_evidence
from app.features.entitlement.service import require_entitlement
from app.db.tenant_lock import lock_tenant
from app.features.assistant.assistant_turn import (PLANNING_CAPABILITY, JsonTextValidator, _clip,
    text_schema, turn_metadata, planning_command, planning_key, retrieve_for_plan)
from app.features.assistant.assistant_planner import planning_prompt, planning_schema, account_tool_allowed, personal_request, PlanValidator, parse_plan, TurnPlan
from app.features.assistant.assistant_reply import reply_prompt, reply_messages
from app.features.assistant.assistant_social import social_act
from app.features.assistant.assistant_documents import (planning_documents, document_first_plan,
    selected_documents, explicit_document_choice, reference_documents, read_document, SummaryValidator, PARTIAL_SUMMARY_NOTICE, PARTIAL_SUMMARY_NOTICE_EN)
from app.features.assistant.assistant_language import answer_language, language_instruction, generation_question, bounded_search_plan, reference_queries
from app.features.assistant.assistant_topic import citation_records, public_citation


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

    async def reuse(self, request, subject, message, prompt, fingerprint, cached, expected_count=0, resolution_kind='EVIDENCE', verify_source=None):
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
                    provider_id=None, model_id=None, correlation_id=request.correlation_id, idempotency_key=request.idempotency_key,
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
                            citations=citation_records(cached.citations,cached.content) if role == "ASSISTANT" else []))
                    conversation.updated_at = now
        except IntegrityError:
            return None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
        return ExecutionResult(identity, "SUCCEEDED", None, None, content=cached.content, retrieved_chunk_count=cached.retrieved_chunk_count,
            history_message_count_used=0, citations=cached.citations)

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

    async def answer(self, request, subject, message, grounded, on_delta=None):
        if subject is None or request.external_actor_id is None:
            raise ExecutionError(ErrorCode.CONVERSATION_INVALID_INPUT)
        if len(message) > self.settings.conversation_message_max_chars:
            raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE)
        association_chat = bool(self.settings.association_document_source_type) and set(request.source_types or ()) == {
            self.settings.association_document_source_type} and request.association_document_ids is not None
        prompt = PROMPTS['assistant.grounded.v9'] if association_chat else PROMPTS["assistant.grounded." + self.settings.assistant_prompt_version]
        # Stable logical request identity, intentionally excludes mutable history,
        # current DB templates/model/context and correlation ID. Existing stateless
        # replay keeps its original full-context fingerprint behavior.
        logical = request.model_dump(mode="json", exclude={"correlation_id", "idempotency_key", "user_message", "no_evidence_message", "association_document_ids", "owner_tool"})
        if request.owner_tool is not None:
            logical['owner_company'] = str(request.owner_tool.company_id)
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
                            # Existing document-only turns predate owner tool scopes.
                            # Their original key may still be retried after deployment.
                            legacy = dict(logical)
                            legacy.pop('owner_company', None)
                            legacy_fingerprint = hashlib.sha256(json.dumps(legacy, sort_keys=True,
                                separators=(',', ':')).encode()).hexdigest()
                            if request.owner_tool is None or old.request_fingerprint != legacy_fingerprint:
                                raise ExecutionError(ErrorCode.IDEMPOTENCY_CONFLICT)
                        saved = await session.scalar(select(AiConversationMessage).where(
                            AiConversationMessage.conversation_id == request.conversation_id,
                            AiConversationMessage.execution_id == old.id,
                            AiConversationMessage.role == "ASSISTANT")) if old.status == "SUCCEEDED" else None
                        return ExecutionResult(old.id, old.status, old.provider_id, old.model_id, duplicate=True,
                            content=saved.content if saved is not None else None,
                            error_code=old.error_code, retrieved_chunk_count=old.retrieved_chunk_count,
                            no_evidence=old.resolution_kind == 'NO_EVIDENCE',
                            history_message_count_used=0, citations=tuple(public_citation(item) for item in (saved.citations or [])) if saved else ())
                count = await session.scalar(select(func.count()).select_from(AiConversationMessage).where(
                    AiConversationMessage.conversation_id == request.conversation_id))
                if count + 2 > self.settings.conversation_max_messages:
                    raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_LIMIT_REACHED)
                from app.features.assistant.conversation_history_cache import load_history
                history = await load_history(self.database, self.settings, session, request, subject, count, association_chat)
            if association_chat:
                return await self._semantic_turn(request, subject, message, grounded, on_delta,
                                                 prompt, fingerprint, count, history)
            history = bounded_history(history, min(self.settings.conversation_history_max_chars,
                self.settings.assistant_history_max_chars))
            route = dialogue_route(message, history)
            if route != 'QUESTION':
                return await self._dialogue_turn(request, subject, message, grounded, on_delta, fingerprint, count, route, history)
            cache, cache_key = AssistantAnswerCache(self.settings, self.database), None
            shareable = independent_question(message)
            public_scope = bool(self.settings.association_document_source_type) and set(request.source_types or ()) == {self.settings.association_document_source_type} and request.association_document_ids is not None
            if shareable and public_scope and cache.enabled and not awaiting_reply(history):
                async with self.database.sessions() as session:
                    cache_key = await cache.fingerprint(session, request, message, prompt)
            if cache_key:
                # Cross-process single flight. Each follower retains its own ownership,
                # execution ID, idempotency and messages; only validated public content is shared.
                shared_lock = UUID(bytes=hashlib.sha256(('answer:' + cache_key).encode()).digest()[:16])
                async with self.serialized(shared_lock, timeout=self.settings.provider_timeout_seconds + 5):
                    return await self._turn(request, subject, message, grounded, on_delta, prompt,
                        fingerprint, count, history, cache, cache_key)
            return await self._turn(request, subject, message, grounded, on_delta, prompt,
                fingerprint, count, history, cache, cache_key)

    async def semantic_stateless(self, request, subject, message, grounded, on_delta=None):
        """Same turn semantics for legacy callers without a conversation; metadata-only replay."""
        if request.idempotency_key is not None:
            identity = UUID(bytes=hashlib.sha256(('stateless:' + str(request.tenant_id) + ':' +
                str(subject) + ':' + request.idempotency_key).encode()).digest()[:16])
            async with self.serialized(identity, timeout=3 * self.settings.provider_timeout_seconds + 5):
                return await self._semantic_stateless(request, subject, message, grounded, on_delta)
        return await self._semantic_stateless(request, subject, message, grounded, on_delta)

    async def _semantic_stateless(self, request, subject, message, grounded, on_delta=None):
        prompt = PROMPTS['assistant.grounded.v9']
        logical = request.model_dump(mode='json', exclude={'correlation_id', 'idempotency_key',
            'no_evidence_message', 'association_document_ids', 'owner_tool'})
        logical.update(subject=subject, prompt_version=prompt.version)
        fingerprint = hashlib.sha256(json.dumps(logical, sort_keys=True, separators=(',', ':')).encode()).hexdigest()
        if request.idempotency_key is not None:
            async with self.database.sessions() as session:
                old = await session.scalar(select(AiExecution).where(AiExecution.tenant_id == request.tenant_id,
                    AiExecution.capability == prompt.key, AiExecution.idempotency_key == request.idempotency_key))
                if old is not None:
                    if old.request_fingerprint != fingerprint:
                        raise ExecutionError(ErrorCode.IDEMPOTENCY_CONFLICT)
                    return ExecutionResult(old.id, old.status, old.provider_id, old.model_id, duplicate=True,
                        error_code=old.error_code, no_evidence=old.resolution_kind == 'NO_EVIDENCE')
        return await self._semantic_run(request, subject, message, grounded, on_delta, prompt,
                                        fingerprint, 0, [], None, None)

    async def _semantic_turn(self, request, subject, message, grounded, on_delta, prompt,
                             fingerprint, count, history):
        cache = AssistantAnswerCache(self.settings, self.database)
        key = None
        # Only a first turn can safely reuse an answer before semantic planning.
        # Later terse requests can omit a subject without using a demonstrative.
        if not history and independent_question(message) and cache.enabled:
            async with self.database.sessions() as session:
                key = await cache.fingerprint(session, request, message, prompt)
        if key:
            shared_lock = UUID(bytes=hashlib.sha256(('answer:' + key).encode()).digest()[:16])
            async with self.serialized(shared_lock, timeout=3 * self.settings.provider_timeout_seconds + 5):
                return await self._semantic_run(request, subject, message, grounded, on_delta, prompt,
                                                fingerprint, count, history, cache, key)
        return await self._semantic_run(request, subject, message, grounded, on_delta, prompt,
                                        fingerprint, count, history, cache, None)

    async def _semantic_run(self, request, subject, message, grounded, on_delta, prompt,
                            fingerprint, count, history, cache, key):
        # Select the requested entity before a document or its shared cache can
        # turn a quoted association into the identity of this tenant.
        command, history_count, _, state = planning_command(request, message, self.settings, history)
        target,source_usage=await self._source_target(request,command,state,grounded,fingerprint)
        if target not in {'OTHER','DOCUMENT'}:
            from app.features.assistant.assistant_source_target import source_reply
            target_prompt,text,missing=await source_reply(self.database,request,target)
            result=await self.reuse(request,subject,message,target_prompt,fingerprint,
                CachedAnswer(text,(),None,0),expected_count=count,resolution_kind='NO_EVIDENCE' if missing else 'EVIDENCE')
            if result is None:raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
            return replace(turn_metadata(result,source_usage,history_count),citations=(),retrieved_chunk_count=0,no_evidence=missing)
        if (target=='DOCUMENT' and not json.loads(state)['state'].get('pending_question')
                and json.loads(state)['state'].get('last_answer_source') not in {None,'DOCUMENTS'}):
            command,history_count,_,state=planning_command(request,message,self.settings,())
        # Only independent questions receive a key. This cache contains
        # document-only answers; API/private/advice branches never publish here.
        if key and not history:
            async with self.database.sessions() as session:
                if await cache.fingerprint(session, request, message, prompt) != key:
                    key = None
            cached = await cache.load(self.database, key, request.tenant_id, question=message)
            if cached is not None:
                result = await self.reuse(request, subject, message, prompt, fingerprint, cached,
                    expected_count=count, resolution_kind='CACHE',
                    verify_source=lambda session: self._cache_still_current(cache, session, key, request, message, prompt))
                if result is not None:
                    return turn_metadata(result,source_usage,history_count)
        # A short request can omit its subject (e.g. a language switch). Do not
        # load OR publish shared answers when this conversation has history.
        if history: key=None
        # Keep bounded, source-backed discourse state for polite requests and
        # follow-ups. Private account fields still pass the ownership guards.
        command,state=await planning_documents(grounded,request,command,state)
        resolve=(json.loads(state)['state'].get('last_answer_source')=='DOCUMENTS'
            and bool(json.loads(state)['state'].get('grounded_reference')))
        # A whole-message greeting/thanks/goodbye needs no planner call; small models misread casual forms
        # ("lô", "rồi") as out-of-scope. While the assistant awaits an answer, "rồi"/"ok" may answer it.
        courtesy=None if json.loads(state)['state'].get('pending_question') else social_act(message)
        if courtesy:
            resolve=False
            # No planner execution exists; the reply below records the turn's own execution.
            plan,planning=TurnPlan('ANSWER_DIRECTLY',social_act=courtesy),ExecutionResult(None,'SUCCEEDED',None,None)
        elif resolve:
            # Interpret the current speech act before adding a prior subject.
            # Otherwise a greeting can be rewritten into another factual query.
            current,_,_,current_state=planning_command(request,message,self.settings,())
            current,current_state=await planning_documents(grounded,request,current,current_state)
            plan,planning=await self._understand(request,current,current_state,grounded,fingerprint,repaired=source_usage.output_repaired)
        else:
            plan,planning=await self._understand(request,command,state,grounded,fingerprint,repaired=source_usage.output_repaired)
        planning=turn_metadata(planning,source_usage,history_count)
        used_reference=False
        if resolve and plan.mode not in {'ANSWER_DIRECTLY','READ_MY_ACCOUNT'}:
            from app.features.assistant.assistant_reference import reference_messages
            reference_command=command.model_copy(update={'messages':reference_messages(state),'idempotency_key':
                planning_key(request)+':context' if request.idempotency_key else None})
            reference,reference_usage=await self._understand(request,reference_command,state,grounded,fingerprint,
                repaired=planning.output_repaired,reference=True)
            planning=turn_metadata(reference_usage,planning,history_count)
            if reference is not None:
                used_reference=True
                plan=replace(reference,document_index=plan.document_index)
        plan=document_first_plan(plan,request,message)
        documents=json.loads(state)['state'].get('documents',[])
        document_ids=selected_documents(plan,documents)
        summary=plan.operation=='SUMMARIZE_DOCUMENT'
        explicit_choice=explicit_document_choice(state,documents)
        if explicit_choice:
            document_ids=explicit_choice
        elif used_reference:
            document_ids=reference_documents(state,documents) or None
        elif summary and len(documents)>1:
            # A valid model ordinal alone does not prove the user selected a
            # document. Ask instead of silently choosing among several sources.
            document_ids=None
        expired_reference=(used_reference and document_ids is None and bool(
            json.loads(state)['state'].get('grounded_reference',{}).get('document_ids')))
        if (summary and document_ids is None and documents) or expired_reference:
            choices='\n'.join(f"{d['index']}. {d['title']}" for d in documents)
            text=('Tài liệu của lượt trước không còn trong các nguồn được phép đọc. Bạn muốn chọn tài liệu nào?\n'
                if expired_reference else 'Bạn muốn tóm tắt tài liệu nào? Vui lòng chọn tên tài liệu:\n')+choices
            if answer_language(message)=='en':
                text=('The previous document is no longer available to read. Which document would you like to choose?\n'
                    if expired_reference else 'Which document would you like summarized? Please choose a title:\n')+choices
            result=await self.reuse(request,subject,message,reply_prompt('ASK_CLARIFICATION',None),fingerprint,
                CachedAnswer(text,(),None,0),expected_count=count,resolution_kind='EVIDENCE')
            if result is None:raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
            return replace(turn_metadata(result,planning,history_count),citations=(),retrieved_chunk_count=0)
        logging.getLogger(__name__).info('assistant_turn_planned mode=%s operation=%s documents=%s history_messages=%s',
            plan.mode,plan.operation,len(document_ids or ()),history_count)
        if plan.mode != 'SEARCH_ASSOCIATION_DOCUMENTS':
            key = None
        if plan.mode == 'READ_MY_ACCOUNT':
            return await self._account_turn(request,subject,message,plan.account_field,fingerprint,count,planning,history_count)
        if not plan.queries:
            from app.features.assistant.assistant_scope import scope_response
            fixed=await scope_response(self.database,request,plan.mode,plan.social_act)
            if fixed is not None:
                # Presentation of a verified scope or a speech act; no generated
                # business facts, provider call, or shared answer-cache entry.
                result=await self.reuse(request,subject,message,reply_prompt(plan.mode,plan.social_act),fingerprint,
                    CachedAnswer(fixed,(),None,0),expected_count=count,resolution_kind='EVIDENCE')
                if result is None:
                    raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
                return replace(turn_metadata(result,planning,history_count),retrieved_chunk_count=0,citations=())
            limit=min(1000,self.settings.assistant_max_output_chars,self.settings.conversation_message_max_chars)
            direct=command.model_copy(update={'capability':prompt.key,'idempotency_key':request.idempotency_key,
                'requested_max_output_tokens':self.settings.clarification_output_tokens,
                'messages':(*reply_messages(message,plan.mode,plan.social_act),Message(role='system',content=language_instruction(message)))})
            async def persist_dialogue(session,identity,content):
                await self._persist_pair(session,request,subject,message,count,identity,content)
            result=await grounded.execution.execute(direct,prompt=reply_prompt(plan.mode,plan.social_act),
                response_schema=text_schema(dialogue=True),
                validator=JsonTextValidator(EvidenceBoundOutputValidator(AssistantOutputValidator(limit,allow_english=True),0,message),
                    require_question=True,output_language=answer_language(message)),repair_invalid_output=not planning.output_repaired,
                success_writer=persist_dialogue,request_identity=fingerprint if request.idempotency_key is not None else None)
            return replace(turn_metadata(result,planning,history_count),retrieved_chunk_count=0,citations=())

        task = '\n'.join(plan.queries)
        command = GroundedExecutionRequest(**request.model_dump(exclude={
            'user_message', 'conversation_id', 'external_actor_id', 'no_evidence_message', 'retrieval_query', 'owner_tool'}),
            capability=prompt.key, retrieval_query=task,
            requested_max_output_tokens=output_token_limit(message, self.settings, operation=plan.operation),
            # User requests resolve reminders/follow-ups; old assistant prose
            # never enters the factual evidence or expands document authority.
            messages=(Message(role='system',content=language_instruction(message)),
                      Message(role='user',content=generation_question(message,task,state))))
        if document_ids is not None:
            command=command.model_copy(update={'association_document_ids':document_ids})
        summary_total=None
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
            queries=reference_queries(queries,state,used_reference,message)
            if not summary and any(request.association_document_ids or ()):
                queries,translation_usage=await self._translate_queries(request,queries,grounded,fingerprint)
                planning=turn_metadata(planning,translation_usage,history_count)
            if summary:
                hits,summary_total=await read_document(grounded,command)
            else:
                hits = await retrieve_for_plan(grounded, command, queries, subject=plan.subject)
            augmented, grounding = await grounded.prepare(command, prompt=prompt, evidence_hits=hits)
        except ExecutionError as error:
            if error.code != ErrorCode.CONTEXT_NOT_FOUND or request.no_evidence_message is None:
                raise
            if request.owner_tool is not None and account_tool_allowed(state):
                from app.features.assistant.assistant_account_recovery import RECOVERY_PROMPT, RECOVERY_SCHEMA, RecoveryValidator, recovery_messages
                fallback=command.model_copy(update={'capability':PLANNING_CAPABILITY,
                    'idempotency_key':planning_key(request)+':account' if request.idempotency_key else None,'requested_max_output_tokens':self.settings.planning_output_tokens,
                    'messages':recovery_messages(json.loads(state)['state'],message)})
                recovered=await grounded.execution.execute(fallback,prompt=RECOVERY_PROMPT,response_schema=RECOVERY_SCHEMA,
                    validator=RecoveryValidator(),repair_invalid_output=not planning.output_repaired,
                    request_identity=fingerprint if request.idempotency_key is not None else None)
                if recovered.duplicate:
                    raise ExecutionError(ErrorCode.UNAVAILABLE,recovered.execution_id)
                planning=turn_metadata(recovered,planning,history_count)
                field=json.loads(recovered.content)['field']
                if field is not None:
                    return await self._account_turn(request,subject,message,field,fingerprint,count,planning,history_count)
            # Persist the approved no-evidence reply so retries do not charge for
            # understanding again or leave the conversation unaware of this turn.
            text = AssistantOutputValidator(self.settings.assistant_max_output_chars,allow_english=True).validate(request.no_evidence_message)
            result = await self.reuse(request, subject, message, prompt, fingerprint,
                CachedAnswer(text, (), None, 0), expected_count=count, resolution_kind='NO_EVIDENCE')
            if result is None:
                raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
            return replace(turn_metadata(result, planning, history_count), no_evidence=True)
        partial_summary=summary_total is not None and grounding.retrieved_chunk_count<summary_total
        if summary:
            guidance=('Tóm tắt các phần tài liệu tham khảo theo thứ tự. Nêu mục đích và các ý chính, không chỉ liệt kê tiêu đề. '
                + ('Chỉ tóm tắt phần được cung cấp; không tuyên bố đã đọc toàn bộ tài liệu.' if partial_summary else 'Đã cung cấp đủ các đoạn của tài liệu được chọn.'))
            augmented=augmented.model_copy(update={'messages':(*augmented.messages,
                Message(role='system',content=guidance))})
        if sum(len(m.content) for m in augmented.messages) > self.settings.conversation_input_max_chars:
            raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE)

        async def persist(session, identity, content):
            await self._persist_pair(session, request, subject, message, count, identity, content, grounding.citations,
                topic=plan.subject)

        answer_limit=min(self.settings.assistant_max_output_chars,self.settings.conversation_message_max_chars)
        summary_notice=PARTIAL_SUMMARY_NOTICE_EN if answer_language(message)=='en' else PARTIAL_SUMMARY_NOTICE
        if partial_summary:
            answer_limit-=len(summary_notice)
            if answer_limit<=0:
                raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE)
        answer_validator=JsonTextValidator(EvidenceBoundOutputValidator(AssistantOutputValidator(answer_limit,allow_english=True), grounding.retrieved_chunk_count,
            grounding.evidence_text,complete_dates=True,user_text=message),allow_plain=True,output_language=answer_language(message),language_evidence=grounding.evidence_text)
        if summary:answer_validator=SummaryValidator(answer_validator,partial_summary,summary_notice)
        result = await grounded.execution.execute(augmented, grounding=grounding, prompt=prompt,
            repair_invalid_output=not planning.output_repaired,
            request_identity=fingerprint if request.idempotency_key is not None else None,
            # Plain prose, as prompt v5 asks: under a JSON grammar small models emitted garbled escaped Vietnamese.
            # Provider deltas are held by GroundedAssistantService until this validation and persistence succeed.
            response_schema=None, trim_truncated_prose=True,
            validator=answer_validator,
            success_writer=persist, **({'on_delta': on_delta} if on_delta is not None else {}))
        if result.status == 'SUCCEEDED' and result.content is not None and not result.duplicate:
            await self._cache_answer(cache, key, request, message, prompt,
                CachedAnswer(result.content, grounding.citations, grounding.context_fingerprint,
                    grounding.retrieved_chunk_count, source_backed=source_backed_answer(result.content, grounding.evidence_passages),
                    question=message))
        return replace(turn_metadata(result, planning, history_count), citations=grounding.citations)

    async def _translate_queries(self,request,queries,grounded,fingerprint):
        if any(answer_language(query)=='en' for query in queries):return queries,ExecutionResult(None,'SUCCEEDED',None,None)
        from app.features.assistant.assistant_query_translation import TRANSLATION_PROMPT,TRANSLATION_SCHEMA,TranslationValidator,translation_messages
        from app.features.execution.schemas import ExecutionRequest
        original=queries[-1]
        command=ExecutionRequest(tenant_id=request.tenant_id,capability=PLANNING_CAPABILITY,
            correlation_id=request.correlation_id,idempotency_key=planning_key(request)+':translate' if request.idempotency_key else None,
            requested_max_output_tokens=min(256,self.settings.planning_output_tokens),messages=translation_messages(original))
        usage=await grounded.execution.execute(command,prompt=TRANSLATION_PROMPT,response_schema=TRANSLATION_SCHEMA,
            validator=TranslationValidator(original),repair_invalid_output=False,
            request_identity=fingerprint if request.idempotency_key is not None else None)
        if usage.duplicate:raise ExecutionError(ErrorCode.UNAVAILABLE,usage.execution_id)
        translated=json.loads(usage.content)['query']
        return list(dict.fromkeys((queries[0],translated)))[:2],usage

    async def _source_target(self,request,command,state,grounded,fingerprint):
        from app.features.assistant.assistant_source_target import SOURCE_PROMPT,SOURCE_SCHEMA,source_messages,SourceTargetValidator,explicit_document_scope,names_a_person
        if explicit_document_scope(request.user_message):return 'DOCUMENT',ExecutionResult(None,'SUCCEEDED',None,None)
        if social_act(request.user_message):return 'OTHER',ExecutionResult(None,'SUCCEEDED',None,None)
        source=command.model_copy(update={'messages':source_messages(state),
            'requested_max_output_tokens':min(self.settings.planning_output_tokens,128),
            'idempotency_key':planning_key(request)+':source' if request.idempotency_key else None})
        try:
            usage=await grounded.execution.execute(source,prompt=SOURCE_PROMPT,response_schema=SOURCE_SCHEMA,
                validator=SourceTargetValidator(),repair_invalid_output=True,
                request_identity=fingerprint if request.idempotency_key is not None else None)
            if usage.duplicate:raise ExecutionError(ErrorCode.UNAVAILABLE,usage.execution_id)
            target=json.loads(usage.content)['target']
            # A role answer (ask which person, or the association's head) needs a person or role in the request.
            if target in {'CLARIFY_PERSON','ASSOCIATION_LEADERSHIP'} and not names_a_person(request.user_message):target='OTHER'
            return target,usage
        except ExecutionError as error:
            if error.code!=ErrorCode.ASSISTANT_INVALID_RESPONSE or error.execution_id is None:raise
            async with self.database.sessions() as session:
                failed=await session.get(AiExecution,error.execution_id)
                if failed is None or failed.status!='FAILED':raise
            return 'UNRESOLVED',ExecutionResult(failed.id,'FAILED',failed.provider_id,failed.model_id,output_repaired=True)

    async def _understand(self, request, command, state, grounded, fingerprint, *, repaired=False,reference=False):
        from app.features.assistant.assistant_reference import REFERENCE_PROMPT,REFERENCE_SCHEMA,ReferenceValidator
        try:
            planning = await grounded.execution.execute(command, prompt=REFERENCE_PROMPT if reference else planning_prompt(state),
                # Qwen's oneOf grammar favours the shortest branch (HELP) even
                # for document questions. Server validators retain the strict
                # per-tool contract; the transport only constrains valid JSON.
                response_schema={'type':'object'},
                validator=(ReferenceValidator if reference else PlanValidator)(frozenset(evidence_numbers(state)),state),
                repair_invalid_output=not repaired,
                request_identity=fingerprint if request.idempotency_key is not None else None)
            if planning.duplicate:
                raise ExecutionError(ErrorCode.UNAVAILABLE, planning.execution_id)
            plan=None if reference and json.loads(planning.content)=={'action':'OTHER'} else parse_plan(planning.content)
        except ExecutionError as invalid:
            if invalid.code != ErrorCode.ASSISTANT_INVALID_RESPONSE or invalid.execution_id is None:
                raise
            async with self.database.sessions() as session:
                failed = await session.get(AiExecution,invalid.execution_id)
                if failed is None or failed.status!='FAILED':
                    raise invalid
                planning=ExecutionResult(failed.id,'FAILED',failed.provider_id,failed.model_id,
                    output_repaired=True)
            # A failed tool plan cannot authorize an account read. A literal,
            # bounded search of the existing allowlist is still safe and useful.
            plan=None if reference else (bounded_search_plan(state,request.user_message)
                if request.association_document_ids is not None else TurnPlan('ASK_CLARIFICATION'))
        return plan, planning

    async def _account_turn(self,request,subject,message,field,fingerprint,count,planning,history_count):
        from app.features.assistant.assistant_account import ACCOUNT_PROMPT, account_response
        from app.features.assistant.assistant_account_client import read_account
        context=await read_account(request,self.settings)
        content,missing=account_response(context,field)
        result=await self.reuse(request,subject,message,ACCOUNT_PROMPT,fingerprint,
            CachedAnswer(content,(),None,0),expected_count=count,
            resolution_kind='NO_EVIDENCE' if missing else 'EVIDENCE')
        if result is None:raise ExecutionError(ErrorCode.CONVERSATION_CONFLICT)
        return replace(turn_metadata(result,planning,history_count),retrieved_chunk_count=0,citations=(),no_evidence=missing)

    async def _turn(self, request, subject, message, grounded, on_delta, prompt,
                    fingerprint, count, history, cache, cache_key):
        # Recheck after waiting for another generator; documents/package may have changed.
        if cache_key:
            async with self.database.sessions() as session:
                current_key = await cache.fingerprint(session, request, message, prompt)
            if current_key != cache_key:
                cache_key = None
            cached = await cache.load(self.database, cache_key, request.tenant_id, question=message)
            if cached is not None:
                reused = await self.reuse(request, subject, message, prompt, fingerprint, cached,
                    expected_count=count, resolution_kind='CACHE',
                    verify_source=lambda session: self._cache_still_current(cache, session, cache_key, request, message, prompt))
                if reused is not None:
                    return reused
        command = GroundedExecutionRequest(**request.model_dump(exclude={"user_message", "conversation_id", "external_actor_id", "no_evidence_message", "owner_tool"}),
            capability=prompt.key, requested_max_output_tokens=output_token_limit(message, self.settings),
            messages=(Message(role="user", content=data_block("USER", contextual_message(message, history))),))
        command = command.model_copy(update={"retrieval_query": followup_query(message, history)})
        previous_evidence = await fresh_previous_evidence(self.database, self.settings, command, history) if rewrite_request(message) else None
        augmented, grounding = await grounded.prepare(command, prompt=prompt,
            **({'evidence_hits': previous_evidence} if previous_evidence is not None else {}))
        public_evidence = (request.association_document_ids is not None and bool(self.settings.association_document_source_type)
            and set(request.source_types or ()) == {self.settings.association_document_source_type}) and not (rewrite_request(message) or short_reply(message))
        direct = (scope_answer(command.retrieval_query, grounding.evidence_passages)
            or factual_answer(command.retrieval_query, grounding.evidence_passages)
            or composite_answer(command.retrieval_query, grounding.evidence_passages)) if public_evidence else None
        if direct is None and not (rewrite_request(message) or short_reply(message)):
            direct = insufficient_answer(message, grounding.citations, request.association_document_ids)
        if direct is None and not (rewrite_request(message) or short_reply(message)):
            direct = verbatim_answer(message, grounding.citations, request.association_document_ids)
        if direct is None and not (rewrite_request(message) or short_reply(message)):
            direct = extractive_summary(message, grounding.citations, request.association_document_ids, grounding.evidence_text)
        if direct is not None:
            try:
                direct = AssistantOutputValidator(min(self.settings.assistant_max_output_chars,
                    self.settings.conversation_message_max_chars)).validate(direct)
            except ExecutionError:
                direct = None
        if direct is not None:
            reused = await self.reuse(request, subject, message, prompt, fingerprint,
                CachedAnswer(direct, grounding.citations, grounding.context_fingerprint, grounding.retrieved_chunk_count), expected_count=count)
            if reused is not None:
                await self._cache_answer(cache, cache_key, request, message, prompt,
                    CachedAnswer(direct, grounding.citations, grounding.context_fingerprint, grounding.retrieved_chunk_count,
                        source_backed=source_backed_answer(direct, grounding.evidence_passages), question=message))
                return reused
        base_chars = sum(len(m.content) for m in augmented.messages)
        if base_chars > self.settings.conversation_input_max_chars:
            raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE)
        budget = min(self.settings.conversation_history_max_chars, self.settings.assistant_history_max_chars, self.settings.conversation_input_max_chars - base_chars)
        selected, used = [], 0
        # Newest-first complete pairs; never skip a large recent pair to
        # cherry-pick older context, never send an orphan ASSISTANT message.
        relevant_history = history if needs_previous_context(message) else ()
        for index in range(0, len(relevant_history) - 1, 2):
            assistant, user = relevant_history[index:index+2]
            if assistant.role != "ASSISTANT" or user.role != "USER" or assistant.execution_id != user.execution_id:
                break
            pair = [Message(role="user", content=user.content), Message(role="assistant", content=assistant.content)]
            size = sum(len(m.content) for m in pair)
            if used + size > budget:
                break
            selected[0:0] = pair
            used += size
        augmented = augmented.model_copy(update={"messages": (*augmented.messages[:2], *selected, augmented.messages[-1])})

        async def persist_pair(session, execution_id, content):
            # The execution SUCCEEDED update and both messages commit together.
            # Provider/DB are NOT atomic; failed commit is safe failure, no retry.
            await self._persist_pair(session, request, subject, message, count, execution_id, content, grounding.citations)

        result = await grounded.execution.execute(augmented, grounding=grounding, prompt=prompt,
            request_identity=fingerprint if request.idempotency_key is not None else None,
            validator=EvidenceBoundOutputValidator(AssistantOutputValidator(min(self.settings.assistant_max_output_chars,
                self.settings.conversation_message_max_chars)), grounding.retrieved_chunk_count, grounding.evidence_text), success_writer=persist_pair,
            **({"on_delta": on_delta} if on_delta is not None else {}))
        if result.status == "SUCCEEDED" and result.content is not None and not result.duplicate:
            await self._cache_answer(cache, cache_key, request, message, prompt, CachedAnswer(result.content, grounding.citations,
                grounding.context_fingerprint, grounding.retrieved_chunk_count, question=message))
        return replace(result, history_message_count_used=len(selected),
            citations=grounding.citations if result.status == "SUCCEEDED" and result.content is not None else ())

    async def _persist_pair(self, session, request, subject, message, count, execution_id, content, citations=(), *, topic=None):
        if request.conversation_id is None:
            return  # Stateless API retains execution metadata, not raw conversation content.
        conversation = await self.owned(session, request.conversation_id, request.tenant_id,
            subject, request.external_actor_id, row_lock=True)
        for offset, role, value in ((1, 'USER', message), (2, 'ASSISTANT', content)):
            session.add(AiConversationMessage(conversation_id=conversation.id, sequence_number=count + offset,
                role=role, content=value, content_sha256=hashlib.sha256(value.encode()).hexdigest(), execution_id=execution_id,
                citations=citation_records(citations,content,topic) if role == 'ASSISTANT' else []))
        conversation.updated_at = utc_now()

    async def _dialogue_turn(self, request, subject, message, grounded, on_delta, fingerprint, count, route, history):
        command, prompt = dialogue_command(request, message, self.settings, route=route, history=history)

        async def persist(session, execution_id, content):
            await self._persist_pair(session, request, subject, message, count, execution_id, content)

        result = await grounded.execution.execute(command, prompt=prompt,
            request_identity=fingerprint if request.idempotency_key is not None else None,
            validator=AssistantOutputValidator(min(768, self.settings.assistant_max_output_chars,
                self.settings.conversation_message_max_chars)), success_writer=persist,
            **({'on_delta': on_delta} if on_delta is not None else {}))
        return replace(result, history_message_count_used=len(command.messages) - 2, retrieved_chunk_count=0, citations=())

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


def awaiting_reply(history):
    """The newest assistant message asked the user something, so the next message may be its answer."""
    latest = history[0] if history else None
    return bool(latest is not None and getattr(latest, 'role', None) == 'ASSISTANT'
                and getattr(latest, 'content', '').rstrip().endswith('?'))
