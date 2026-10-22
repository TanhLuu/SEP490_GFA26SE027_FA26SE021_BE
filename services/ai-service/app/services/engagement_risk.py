"""AI-owned transparent decision support. No provider, private context or business mutation."""
from dataclasses import dataclass
from datetime import datetime, timezone
from decimal import Decimal
from uuid import UUID, uuid4
from sqlalchemy import select, text
from sqlalchemy.exc import SQLAlchemyError
from app.models import AiEngagementAnalysis, AiExecution
from app.schemas.engagement_risk import EngagementRiskV2Body
from app.services.errors import ErrorCode, ExecutionError
from app.services.recommendation_service import hash_json
from app.services.advisory_support import sha

VERSION = "engagement-risk-v3"
EXPLANATION_LIMIT = 512


def calculate_probability(body: EngagementRiskV2Body):
    """ML estimate for the next 30 days; rule score is independent explanatory data.

    Transport/persistence integration is coordinated with the schema owner before
    exposing new response fields. This function never mutates business data.
    """
    from datetime import timedelta
    from app.services.engagement_ml import predict, RiskPrediction
    if body.window_end-body.window_start != timedelta(days=30):
        return RiskPrediction(None, None, 'RULES_ONLY')
    return predict(body.signals, window_end=body.window_end, membership_ends_at=body.membership_ends_at,
                   membership_already_renewed=body.membership_already_renewed)


def _number(value: Decimal) -> str:
    text = format(value.normalize(), "f")
    return text.rstrip("0").rstrip(".") if "." in text else text


def calculate_v2(body: EngagementRiskV2Body):
    """Only applicable opportunities contribute to the denominator. Login alone cannot classify a member."""
    contributions = []
    maximum = Decimal(0)
    earned = Decimal(0)
    meaningful = False
    for signal in body.signals:
        available = signal.available and signal.weight > 0
        points = signal.weight * min(signal.value, signal.cap) if available else Decimal(0)
        if available:
            maximum += signal.weight * signal.cap
            meaningful |= signal.code != "OWNER_SIGNED_IN"
        earned += points
        contributions.append({"code": signal.code, "value": signal.value,
            "points": points.quantize(Decimal("0.01")), "available": available})
    if not meaningful or maximum == 0:
        return None, "UNKNOWN", "Chưa đủ hoạt động có thể tham gia để xếp loại trong 30 ngày.", tuple(contributions), maximum
    score = min(Decimal(100), earned / maximum * 100).quantize(Decimal("0.01"))
    risk = "LOW" if score >= body.low_threshold else "MEDIUM" if score >= body.medium_threshold else "HIGH"
    explanation = f"Điểm hoạt động {_number(score)}/100 trong 30 ngày; đạt {_number(earned)}/{_number(maximum)} điểm áp dụng."
    for signal, contribution in zip(body.signals, contributions):
        if not contribution["available"]:
            continue
        part = f" {signal.label}: {_number(signal.value)} (+{_number(contribution['points'])})."
        if len(explanation) + len(part) > EXPLANATION_LIMIT:
            break
        explanation += part
    return score, risk, explanation, tuple(contributions), maximum


@dataclass(frozen=True)
class EngagementRiskResult:
    tenant_id: UUID
    company_id: UUID
    membership_id: UUID
    score: Decimal | None
    risk_level: str
    explanation_summary: str
    calculated_at: datetime
    calculation_version: str
    analysis_id: UUID
    duplicate: bool
    available_points: Decimal
    # ML estimate stored with the analysis; NULL for rows made before the model existed.
    risk_probability: Decimal | None = None
    model_version: str | None = None
    model_status: str | None = None


@dataclass(frozen=True)
class EngagementRiskV2Result(EngagementRiskResult):
    # Per-signal points belong to this exact idempotent input.
    contributions: tuple = ()


class EngagementRiskService:
    def __init__(self, database):
        self.database = database

    @staticmethod
    def result(row, duplicate, version=VERSION):
        return EngagementRiskResult(row.tenant_id, UUID(row.external_subject_id), row.membership_id,
            row.numeric_score, row.risk_level, row.rationale_text, row.created_at, version, row.id, duplicate, row.available_points,
            row.risk_probability, row.ml_model_version, row.ml_status)

    async def analyze_v2(self, body: EngagementRiskV2Body, correlation_id: str, key: str):
        calculation = calculate_v2(body)
        # Local artifact only, no network: safe to evaluate before taking the company lock.
        prediction = calculate_probability(body)
        result = await self._analyze(body, correlation_id, key, VERSION, lambda: (calculation[0], calculation[1], calculation[2], calculation[4]),
            prediction)
        return EngagementRiskV2Result(**result.__dict__, contributions=calculation[3])

    async def _analyze(self, body, correlation_id: str, key: str, version: str, scorer, prediction=None):
        """Preserve idempotent replies and reject older owner windows without overwriting newer facts."""
        scoped_key = hash_json([version, key])
        payload = body.fingerprint_payload()
        fingerprint = hash_json({"version": version, **payload})
        try:
            async with self.database.sessions() as session, session.begin():
                # Serialize per company before reading/replay/clock allocation. No network under lock.
                await session.execute(text("SELECT pg_advisory_xact_lock(hashtextextended(:key, 0))"),
                    {"key": f"engagement-risk:{body.tenant_id}:{body.company_id}"})
                query = select(AiEngagementAnalysis).where(AiEngagementAnalysis.tenant_id == body.tenant_id,
                    AiEngagementAnalysis.subject_type == version, AiEngagementAnalysis.prompt_key == version,
                    AiEngagementAnalysis.external_subject_id == str(body.company_id))
                existing = await session.scalar(query.where(AiEngagementAnalysis.idempotency_key == scoped_key))
                if existing is not None:
                    if existing.input_fingerprint != fingerprint:
                        raise ExecutionError(ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT)
                    return self.result(existing, True, version)
                latest = await session.scalar(query.order_by(AiEngagementAnalysis.created_at.desc()).limit(1))
                # Older owner window cannot create a fresh calculation overwriting newer context.
                if latest is not None and body.window_end < datetime.fromisoformat(latest.subject_version):
                    raise ExecutionError(ErrorCode.ADVISORY_IN_PROGRESS)
                now = await session.scalar(text("SELECT clock_timestamp()"))
                if latest is not None and now <= latest.created_at:
                    raise ExecutionError(ErrorCode.ADVISORY_IN_PROGRESS)
                score, risk, explanation, maximum = scorer()
                execution = AiExecution(id=uuid4(), tenant_id=body.tenant_id, capability=version,
                    correlation_id=correlation_id, idempotency_key=f"{body.company_id}:{key}" if len(key)<=90 else sha(str(body.company_id)+key),
                    request_fingerprint=fingerprint, context_fingerprint=fingerprint, retrieved_chunk_count=0,
                    status="SUCCEEDED", started_at=now, completed_at=now, input_tokens=0, output_tokens=0, total_tokens=0)
                session.add(execution)
                await session.flush()
                row = AiEngagementAnalysis(id=uuid4(), tenant_id=body.tenant_id, subject_type=version,
                    external_subject_id=str(body.company_id), subject_version=body.window_end.isoformat(),
                    execution_id=execution.id, idempotency_key=scoped_key, input_fingerprint=fingerprint,
                    context_fingerprint=fingerprint, retrieved_chunk_count=0, prompt_key=version, prompt_version=version.rsplit("-", 1)[-1],
                    engagement_level={"LOW":"HIGH", "MEDIUM":"MEDIUM", "HIGH":"LOW", "UNKNOWN":"UNKNOWN"}[risk],
                    rationale_text=explanation, rationale_sha256=sha(explanation), created_at=now,
                    membership_id=body.membership_id, numeric_score=score, risk_level=risk, available_points=maximum,
                    risk_probability=None if prediction is None or prediction.probability is None else Decimal(str(prediction.probability)),
                    ml_model_version=None if prediction is None else prediction.model_version,
                    ml_status=None if prediction is None else prediction.status)
                session.add(row)
                await session.flush()
                return self.result(row, False, version)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE) from None
