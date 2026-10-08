"""AI-owned transparent decision support. No provider, private context or business mutation."""
from dataclasses import dataclass
from datetime import datetime, timezone
from decimal import Decimal
from uuid import UUID, uuid4
from sqlalchemy import select, text
from sqlalchemy.exc import SQLAlchemyError
from app.models import AiEngagementAnalysis, AiExecution
from app.schemas.engagement_risk import EngagementRiskBody
from app.services.errors import ErrorCode, ExecutionError
from app.services.recommendation_service import hash_json
from app.services.advisory_support import sha

VERSION = "engagement-risk-v1"
# Defined policy: 0..100, higher participation => lower inactivity risk.
# 20 for active membership + 15 per distinct attended event (cap 4)
# + 10 per identified, non-anonymous survey (cap 2), over exactly 30 days.
def calculate(body: EngagementRiskBody):
    score = Decimal(20 * int(body.membership_active) + 15 * min(body.attended_events, 4)
                    + 10 * min(body.responded_surveys, 2))
    risk = "LOW" if score >= 70 else "MEDIUM" if score >= 40 else "HIGH"
    explanation = (f"30-day participation metadata: membership active={str(body.membership_active).lower()}; "
                   f"attended events={body.attended_events}; identified surveys={body.responded_surveys}. "
                   "Decision support only; no automatic business action.")
    return score, risk, explanation


@dataclass(frozen=True)
class EngagementRiskResult:
    tenant_id: UUID
    company_id: UUID
    membership_id: UUID
    score: Decimal
    risk_level: str
    explanation_summary: str
    calculated_at: datetime
    calculation_version: str
    analysis_id: UUID
    duplicate: bool


class EngagementRiskService:
    def __init__(self, database):
        self.database = database

    @staticmethod
    def result(row, duplicate):
        return EngagementRiskResult(row.tenant_id, UUID(row.external_subject_id), row.membership_id,
            row.numeric_score, row.risk_level, row.rationale_text, row.created_at, VERSION, row.id, duplicate)

    async def analyze(self, body: EngagementRiskBody, correlation_id: str, key: str):
        scoped_key = hash_json([VERSION, key])
        fingerprint = hash_json({"version": VERSION, **body.model_dump(mode="json")})
        try:
            async with self.database.sessions() as session, session.begin():
                # Serialize per company before reading/replay/clock allocation. No network under lock.
                await session.execute(text("SELECT pg_advisory_xact_lock(hashtextextended(:key, 0))"),
                    {"key": f"engagement-risk:{body.tenant_id}:{body.company_id}"})
                query = select(AiEngagementAnalysis).where(AiEngagementAnalysis.tenant_id == body.tenant_id,
                    AiEngagementAnalysis.subject_type == VERSION, AiEngagementAnalysis.prompt_key == VERSION,
                    AiEngagementAnalysis.external_subject_id == str(body.company_id))
                existing = await session.scalar(query.where(AiEngagementAnalysis.idempotency_key == scoped_key))
                if existing is not None:
                    if existing.input_fingerprint != fingerprint:
                        raise ExecutionError(ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT)
                    return self.result(existing, True)
                latest = await session.scalar(query.order_by(AiEngagementAnalysis.created_at.desc()).limit(1))
                # Older owner window cannot create a fresh calculation overwriting newer context.
                if latest is not None and body.window_end < datetime.fromisoformat(latest.subject_version):
                    return self.result(latest, True)
                now = await session.scalar(text("SELECT clock_timestamp()"))
                if latest is not None and now <= latest.created_at:
                    raise ExecutionError(ErrorCode.ADVISORY_IN_PROGRESS)
                score, risk, explanation = calculate(body)
                execution = AiExecution(id=uuid4(), tenant_id=body.tenant_id, capability=VERSION,
                    correlation_id=correlation_id, idempotency_key=f"{body.company_id}:{key}" if len(key)<=90 else sha(str(body.company_id)+key),
                    request_fingerprint=fingerprint, context_fingerprint=fingerprint, retrieved_chunk_count=0,
                    status="SUCCEEDED", started_at=now, completed_at=now, input_tokens=0, output_tokens=0, total_tokens=0)
                session.add(execution)
                await session.flush()
                row = AiEngagementAnalysis(id=uuid4(), tenant_id=body.tenant_id, subject_type=VERSION,
                    external_subject_id=str(body.company_id), subject_version=body.window_end.isoformat(),
                    execution_id=execution.id, idempotency_key=scoped_key, input_fingerprint=fingerprint,
                    context_fingerprint=fingerprint, retrieved_chunk_count=0, prompt_key=VERSION, prompt_version="v1",
                    engagement_level={"LOW":"HIGH", "MEDIUM":"MEDIUM", "HIGH":"LOW"}[risk],
                    rationale_text=explanation, rationale_sha256=sha(explanation), created_at=now,
                    membership_id=body.membership_id, numeric_score=score, risk_level=risk)
                session.add(row)
                await session.flush()
                return self.result(row, False)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE) from None
