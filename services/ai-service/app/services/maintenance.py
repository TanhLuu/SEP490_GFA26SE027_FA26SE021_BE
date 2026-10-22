"""Explicit opt-in derived projection purge; never erase execution/advisory truth."""
import asyncio
from dataclasses import dataclass
from datetime import timedelta

from sqlalchemy import BigInteger, and_, case, cast, delete, exists, func, or_, select
from sqlalchemy.orm import aliased

from app.db.base import utc_now
from app.db.tenancy import each_scope
from app.models import AiContextChunk, AiContextDocument, AiMatchCandidate, AiRecommendationResult
from app.models import AiConversation, AiConversationMessage
from app.services.context_ingestion import PURGED_VERSION
from app.services.conversations import lock_key
from sqlalchemy import text
from app.services.execution_recovery import ExecutionRecovery
from app.services.token_budget import TokenBudget
from app.services.errors import ErrorCode, ExecutionError


@dataclass(frozen=True)
class PurgeCounts:
    context_documents_deleted: int = 0
    context_chunks_deleted: int = 0
    candidates_deleted: int = 0
    conversations_deleted: int = 0
    conversation_messages_deleted: int = 0


class ProjectionMaintenance:
    BATCH_SIZE = 100

    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    async def purge_obsolete(self) -> PurgeCounts:
        # Direct operational invocation is testable, but still requires both opt-ins.
        if not self.settings.maintenance_enabled:
            return PurgeCounts()
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        cutoff = utc_now() - timedelta(days=self.settings.projection_purge_after_days)

        def obsolete(model):
            # Recent updates postpone deletion, even if the expiry itself is old.
            return and_(model.updated_at < cutoff, or_(model.is_active.is_(False), model.expires_at < cutoff))

        async with self.database.sessions.begin() as session:
            # A deleted association document's tombstone is kept forever: removing it would let an upload still
            # running at deletion time write the document back (see ContextIngestionService.purge_document).
            docs = (await session.scalars(select(AiContextDocument.id).where(obsolete(AiContextDocument),
                AiContextDocument.source_version != PURGED_VERSION, self.settings.projection_purge_after_days > 0)
                .order_by(AiContextDocument.updated_at, AiContextDocument.id).limit(self.BATCH_SIZE)
                .with_for_update(skip_locked=True))).all()
            chunks_deleted = docs_deleted = 0
            if docs:
                # Locked parent rows and RESTRICT FKs protect concurrent writers.
                chunks_deleted = (await session.execute(delete(AiContextChunk).where(AiContextChunk.document_id.in_(docs)))).rowcount
                docs_deleted = (await session.execute(delete(AiContextDocument).where(AiContextDocument.id.in_(docs)))).rowcount
            referenced = exists(select(AiRecommendationResult.id).where(AiRecommendationResult.candidate_id == AiMatchCandidate.id))
            newer = aliased(AiMatchCandidate)
            def source_component(row, position):
                return case((row.source_version.like("cm:%"), cast(func.split_part(row.source_version, ":", position), BigInteger)), else_=-1)
            has_newer = exists(select(newer.id).where(newer.tenant_id == AiMatchCandidate.tenant_id,
                newer.external_candidate_id == AiMatchCandidate.external_candidate_id,
                newer.candidate_type == AiMatchCandidate.candidate_type,
                or_(source_component(newer, 3) > source_component(AiMatchCandidate, 3),
                    and_(source_component(newer, 3) == source_component(AiMatchCandidate, 3),
                         source_component(newer, 4) > source_component(AiMatchCandidate, 4)))))
            # Keep the latest Company version marker, including inactive minimal tombstones.
            # Purging it would let an old replay reactivate a former member after retention.
            purgeable = or_(~AiMatchCandidate.external_candidate_id.startswith("cm:"), has_newer)
            candidates = (await session.scalars(select(AiMatchCandidate.id).where(obsolete(AiMatchCandidate), ~referenced, purgeable, self.settings.projection_purge_after_days > 0)
                .order_by(AiMatchCandidate.updated_at, AiMatchCandidate.id).limit(self.BATCH_SIZE)
                .with_for_update(skip_locked=True))).all()
            candidates_deleted = 0
            if candidates:
                candidates_deleted = (await session.execute(delete(AiMatchCandidate).where(AiMatchCandidate.id.in_(candidates), ~referenced))).rowcount
            conversations_deleted = messages_deleted = 0
            if self.settings.conversation_purge_after_days > 0:
                conversation_cutoff = utc_now() - timedelta(days=self.settings.conversation_purge_after_days)
                ids = (await session.scalars(select(AiConversation.id).where(
                    AiConversation.updated_at < conversation_cutoff,
                    or_(AiConversation.is_active.is_(False), AiConversation.expires_at < conversation_cutoff))
                    .order_by(AiConversation.updated_at, AiConversation.id).limit(self.BATCH_SIZE)
                    .with_for_update(skip_locked=True))).all()
                for identity in ids:
                    # Nonblocking: no deadlock with an in-flight turn. The same
                    # key guards the provider-through-persistence boundary.
                    if not await session.scalar(text("SELECT pg_try_advisory_xact_lock(:key)"), {"key": lock_key(identity)}):
                        continue
                    messages_deleted += (await session.execute(delete(AiConversationMessage).where(AiConversationMessage.conversation_id == identity))).rowcount
                    conversations_deleted += (await session.execute(delete(AiConversation).where(AiConversation.id == identity))).rowcount
            return PurgeCounts(docs_deleted, chunks_deleted, candidates_deleted, conversations_deleted, messages_deleted)


async def maintenance_loop(database, settings, logger):
    recovery, purge = ExecutionRecovery(database, settings), ProjectionMaintenance(database, settings)
    while True:
        await asyncio.sleep(settings.maintenance_interval_seconds)
        try:
            # Sequential cycles cannot overlap within this process. Row locks and
            # SKIP LOCKED protect explicitly enabled maintenance on other replicas.
            # One pass per association schema when isolated (service-wide when shared).
            failed = lambda tenant: logger.warning("maintenance_failed tenant=%s", tenant)
            recovered = sum(await each_scope(database, recovery.recover_stale, failed))
            await each_scope(database, TokenBudget(database, settings).recover_stale, failed)
            parts = await each_scope(database, purge.purge_obsolete, failed)
            counts = PurgeCounts(*(sum(getattr(part, name) for part in parts) for name in PurgeCounts.__dataclass_fields__))
            logger.info("maintenance_completed recovered=%d documents=%d chunks=%d candidates=%d conversations=%d messages=%d",
                recovered, counts.context_documents_deleted, counts.context_chunks_deleted, counts.candidates_deleted,
                counts.conversations_deleted, counts.conversation_messages_deleted)
        except asyncio.CancelledError:
            raise
        except Exception:
            logger.warning("maintenance_failed")  # No SQL/connection/content exception.
