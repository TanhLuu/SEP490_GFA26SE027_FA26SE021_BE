"""Tenant/service/actor-scoped, finite conversation memory with no automatic retry."""
import asyncio
import hashlib
import json
import re
from contextlib import asynccontextmanager
from dataclasses import asdict, replace
from datetime import timedelta

from uuid import uuid4

from sqlalchemy import func, select, text
from sqlalchemy.exc import IntegrityError, SQLAlchemyError

from app.db.base import utc_now
from app.models import AiConversation, AiConversationMessage, AiExecution
from app.prompts.registry import PROMPTS
from app.schemas.context import GroundedExecutionRequest
from app.schemas.execution import ContextCitation, ExecutionResult, Message
from app.services.advisory_support import data_block
from app.services.errors import ErrorCode, ExecutionError
from app.services.output_validation import PlainTextOutputValidator, GroundedOutputValidator
from app.services.assistant_cache import AssistantAnswerCache, CachedAnswer
from app.services.entitlement import require_entitlement
from app.services.token_budget import lock_tenant


def lock_key(identity):
    # Fixed cross-replica 64-bit key; a hash collision only serializes unrelated
    # conversations, never grants access. No Python process-randomized hash().
    return int.from_bytes(hashlib.sha256(identity.bytes).digest()[:8], "big", signed=True)


class ConversationService:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    @asynccontextmanager
    async def serialized(self, identity):
        if self.database.conversation_locks is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        connection = None
        try:
            connection = await self.database.conversation_locks.connect()
            async with asyncio.timeout(self.settings.conversation_lock_timeout_seconds):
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

    async def reuse(self, request, subject, message, prompt, fingerprint, cached):
        """Records a cached opening answer as this turn: a zero-token SUCCEEDED execution and both messages, in one commit.

        Returns None when another turn landed first or the idempotency key was claimed meanwhile; the caller then takes
        the normal path, which resolves both cases."""
        identity, now = uuid4(), utc_now()
        try:
            async with self.database.sessions.begin() as session:
                # Same admission order as a provider execution, without a token reservation.
                await lock_tenant(session, request.tenant_id)
                await require_entitlement(session, request.tenant_id)
                conversation = await self.owned(session, request.conversation_id, request.tenant_id,
                    subject, request.external_actor_id, row_lock=True)
                if await session.scalar(select(func.count()).select_from(AiConversationMessage).where(
                        AiConversationMessage.conversation_id == conversation.id)):
                    return None
                session.add(AiExecution(id=identity, tenant_id=request.tenant_id, capability=prompt.key,
                    provider_id=None, model_id=None, correlation_id=request.correlation_id, idempotency_key=request.idempotency_key,
                    request_fingerprint=fingerprint if request.idempotency_key is not None else None,
                    context_fingerprint=cached.context_fingerprint, retrieved_chunk_count=cached.retrieved_chunk_count,
                    prompt_key=prompt.key, prompt_version=prompt.version, status="SUCCEEDED", started_at=now,
                    completed_at=now, input_tokens=0, output_tokens=0, total_tokens=0))
                await session.flush()
                for offset, role, value in ((1, "USER", message), (2, "ASSISTANT", cached.content)):
                    session.add(AiConversationMessage(conversation_id=conversation.id, sequence_number=offset,
                        role=role, content=value, content_sha256=hashlib.sha256(value.encode()).hexdigest(), execution_id=identity,
                        citations=[asdict(item) for item in cached.citations] if role == "ASSISTANT" else []))
                conversation.updated_at = now
        except IntegrityError:
            return None
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
        return ExecutionResult(identity, "SUCCEEDED", None, None, content=cached.content, input_tokens=0,
            output_tokens=0, total_tokens=0, retrieved_chunk_count=cached.retrieved_chunk_count,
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
                from app.services.entitlement import require_entitlement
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
        prompt = PROMPTS["assistant.grounded.v3"]
        # Stable logical request identity, intentionally excludes mutable history,
        # current DB templates/model/context and correlation ID. Existing stateless
        # replay keeps its original full-context fingerprint behavior.
        logical = request.model_dump(mode="json", exclude={"correlation_id", "idempotency_key", "user_message", "no_evidence_message", "association_document_ids"})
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
                        return ExecutionResult(old.id, old.status, old.provider_id, old.model_id, duplicate=True,
                            content=saved.content if saved is not None else None,
                            input_tokens=old.input_tokens, output_tokens=old.output_tokens, total_tokens=old.total_tokens,
                            error_code=old.error_code, retrieved_chunk_count=old.retrieved_chunk_count,
                            history_message_count_used=0, citations=tuple(ContextCitation(**item) for item in (saved.citations or [])) if saved else ())
                count = await session.scalar(select(func.count()).select_from(AiConversationMessage).where(
                    AiConversationMessage.conversation_id == request.conversation_id))
                if count + 2 > self.settings.conversation_max_messages:
                    raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_LIMIT_REACHED)
                history = (await session.scalars(select(AiConversationMessage).where(
                    AiConversationMessage.conversation_id == request.conversation_id).order_by(
                    AiConversationMessage.sequence_number.desc()).limit(self.settings.conversation_history_max_messages))).all()
            cache, cache_key = AssistantAnswerCache(self.settings), None
            if count == 0 and cache.enabled:
                # Checked before retrieval: a reused opening answer needs no embedding or provider call.
                async with self.database.sessions() as session:
                    cache_key = await cache.fingerprint(session, request, message, prompt)
                cached = cache.get(cache_key)
                if cached is not None:
                    reused = await self.reuse(request, subject, message, prompt, fingerprint, cached)
                    if reused is not None:
                        return reused
            command = GroundedExecutionRequest(**request.model_dump(exclude={"user_message", "conversation_id", "external_actor_id", "no_evidence_message"}),
                capability=prompt.key, messages=(Message(role="user", content=data_block("USER", message)),))
            augmented, grounding = await grounded.prepare(command, prompt=prompt)
            base_chars = sum(len(m.content) for m in augmented.messages)
            if base_chars > self.settings.conversation_input_max_chars:
                raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE)
            budget = min(self.settings.conversation_history_max_chars, self.settings.conversation_input_max_chars - base_chars)
            selected, used = [], 0
            # Newest-first complete pairs; never skip a large recent pair to
            # cherry-pick older context, never send an orphan ASSISTANT message.
            for index in range(0, len(history) - 1, 2):
                assistant, user = history[index:index+2]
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
                conversation = await self.owned(session, request.conversation_id, request.tenant_id,
                    subject, request.external_actor_id, row_lock=True)
                for offset, role, value in ((1, "USER", message), (2, "ASSISTANT", content)):
                    session.add(AiConversationMessage(conversation_id=conversation.id, sequence_number=count + offset,
                        role=role, content=value, content_sha256=hashlib.sha256(value.encode()).hexdigest(), execution_id=execution_id,
                        citations=[asdict(item) for item in grounding.citations] if role == "ASSISTANT" else []))
                conversation.updated_at = utc_now()

            result = await grounded.execution.execute(augmented, grounding=grounding, prompt=prompt,
                request_identity=fingerprint if request.idempotency_key is not None else None,
                validator=GroundedOutputValidator(PlainTextOutputValidator(min(self.settings.assistant_max_output_chars,
                    self.settings.conversation_message_max_chars), ErrorCode.ASSISTANT_INVALID_RESPONSE), grounding.retrieved_chunk_count), success_writer=persist_pair,
                **({"on_delta": on_delta} if on_delta is not None else {}))
            if result.status == "SUCCEEDED" and result.content is not None and not result.duplicate:
                cache.put(cache_key, CachedAnswer(result.content, grounding.citations,
                    grounding.context_fingerprint, grounding.retrieved_chunk_count))
            return replace(result, history_message_count_used=len(selected),
                citations=grounding.citations if result.status == "SUCCEEDED" and result.content is not None else ())
