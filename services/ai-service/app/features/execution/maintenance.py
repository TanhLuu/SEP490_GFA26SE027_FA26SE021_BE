"""Derived-data purge, each part switched on by its own retention setting; never erase execution/advisory truth
(superseded ranking runs are derived: B2B keeps its own lists)."""
import asyncio
from dataclasses import dataclass
from datetime import timedelta

from sqlalchemy import BigInteger, and_, case, cast, delete, exists, func, or_, select
from sqlalchemy.orm import aliased

from app.db.base import utc_now
from app.db.tenancy import each_scope
from app.models import AiContextChunk, AiContextDocument, AiMatchCandidate, AiRecommendationResult
from app.models import AiRecommendationExplanation, AiRecommendationRun
from app.models import AiConversation
from app.features.knowledge.service import PURGED_VERSION
from app.features.assistant.conversations import erase_conversation, lock_key
from sqlalchemy import text
from app.features.execution.execution_recovery import ExecutionRecovery
from app.core.errors import ErrorCode, ExecutionError


@dataclass(frozen=True)
class PurgeCounts:
    context_documents_deleted: int = 0
    context_chunks_deleted: int = 0
    candidates_deleted: int = 0
    recommendation_runs_deleted: int = 0
    recommendation_results_deleted: int = 0


class ProjectionMaintenance:
    BATCH_SIZE = 100
    # A run holds about top_k results; 1,000 runs per hourly pass outpace a day's background refreshes.
    RUN_BATCH_SIZE = 1000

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
        # Own transaction: a run picked up by a concurrent explanation (RESTRICT FK) only rolls back this part.
        runs_deleted, results_deleted = await self.purge_recommendation_runs()
        return PurgeCounts(docs_deleted, chunks_deleted, candidates_deleted, runs_deleted, results_deleted)

    async def purge_idle_conversations(self) -> int:
        """Chats with the assistant nobody has written in for a while. The history only serves follow-up questions and no
        screen shows it again; an app that is closed or loses its connection cannot say that it is done."""
        async with self.database.sessions.begin() as session:
            ids = (await session.scalars(select(AiConversation.id).where(
                AiConversation.updated_at < utc_now() - timedelta(minutes=self.settings.conversation_idle_minutes))
                .order_by(AiConversation.updated_at, AiConversation.id).limit(self.BATCH_SIZE)
                .with_for_update(skip_locked=True))).all()
            deleted = 0
            for identity in ids:
                # An answer still being written holds this key until it is saved. Nonblocking, so no deadlock with it.
                if await session.scalar(text("SELECT pg_try_advisory_xact_lock(:key)"), {"key": lock_key(identity)}):
                    await erase_conversation(session, identity)
                    deleted += 1
            return deleted

    async def purge_recommendation_runs(self) -> tuple[int, int]:
        """Superseded ranking runs. Each post keeps its latest successful run; runs an explanation cites are advisory
        truth and stay. B2B stores its own list and re-ranks before explaining, so nothing else reads old runs."""
        if self.settings.recommendation_purge_after_days <= 0:
            return 0, 0
        cutoff = utc_now() - timedelta(days=self.settings.recommendation_purge_after_days)
        run = AiRecommendationRun
        newer = aliased(AiRecommendationRun)
        superseded = exists(select(newer.id).where(newer.tenant_id == run.tenant_id, newer.subject_type == run.subject_type,
            newer.external_subject_id == run.external_subject_id, newer.status == "SUCCEEDED",
            or_(newer.started_at > run.started_at, and_(newer.started_at == run.started_at, newer.id > run.id))))
        explained = exists(select(AiRecommendationExplanation.id).where(AiRecommendationExplanation.recommendation_run_id == run.id))
        async with self.database.sessions.begin() as session:
            # Completed runs only; SKIP LOCKED leaves rows a concurrent explanation is referencing.
            ids = (await session.scalars(select(run.id).where(run.status != "RUNNING", run.completed_at < cutoff,
                ~explained, or_(run.status != "SUCCEEDED", superseded))
                .order_by(run.completed_at, run.id).limit(self.RUN_BATCH_SIZE)
                .with_for_update(of=run, skip_locked=True))).all()
            if not ids:
                return 0, 0
            results = (await session.execute(delete(AiRecommendationResult).where(AiRecommendationResult.recommendation_run_id.in_(ids)))).rowcount
            runs = (await session.execute(delete(run).where(run.id.in_(ids)))).rowcount
            return runs, results


async def idle_conversation_loop(database, settings, logger):
    """Every minute, apart from the hourly maintenance: chats go soon after they end."""
    purge = ProjectionMaintenance(database, settings)
    while True:
        await asyncio.sleep(60)
        try:
            deleted = sum(await each_scope(database, purge.purge_idle_conversations,
                                           lambda tenant: logger.warning("idle_conversations_failed tenant=%s", tenant)))
            if deleted:
                logger.info("idle_conversations_deleted count=%d", deleted)
        except asyncio.CancelledError:
            raise
        except Exception:
            logger.warning("idle_conversations_failed")  # No SQL/connection/content exception.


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
            parts = await each_scope(database, purge.purge_obsolete, failed)
            counts = PurgeCounts(*(sum(getattr(part, name) for part in parts) for name in PurgeCounts.__dataclass_fields__))
            logger.info("maintenance_completed recovered=%d documents=%d chunks=%d candidates=%d "
                "recommendation_runs=%d recommendation_results=%d",
                recovered, counts.context_documents_deleted, counts.context_chunks_deleted, counts.candidates_deleted,
                counts.recommendation_runs_deleted, counts.recommendation_results_deleted)
        except asyncio.CancelledError:
            raise
        except Exception:
            logger.warning("maintenance_failed")  # No SQL/connection/content exception.
