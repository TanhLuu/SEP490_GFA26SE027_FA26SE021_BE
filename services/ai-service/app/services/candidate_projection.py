import hashlib
import json
from uuid import UUID

from pydantic import ValidationError
from sqlalchemy import func, select, update
from sqlalchemy.exc import SQLAlchemyError

from app.core.config import Settings
from app.db.base import utc_now
from app.db.session import Database
from app.models import AiMatchCandidate
from app.schemas.matching import CandidateProjectionRequest, CandidateProjectionResult
from app.services.errors import ErrorCode, ExecutionError
from app.services.matching_validation import normalize_match_text


def candidate_lock_key(tenant_id: UUID, candidate_type: str, external_id: str) -> int:
    identity = json.dumps(["AI_MATCH_CANDIDATE", str(tenant_id), candidate_type, external_id], separators=(",", ":"))
    return int.from_bytes(hashlib.sha256(identity.encode()).digest()[:8], "big", signed=True)


class CandidateProjectionService:
    """Approved text projection only; no Company fetching or domain mutation."""
    def __init__(self, database: Database, settings: Settings):
        self.database, self.settings = database, settings

    async def ingest(self, request: CandidateProjectionRequest) -> CandidateProjectionResult:
        try:
            request = CandidateProjectionRequest.model_validate(request.model_dump())
        except ValidationError:
            raise ExecutionError(ErrorCode.MATCH_INVALID_INPUT) from None
        if request.external_candidate_id.startswith("cm:"):
            raise ExecutionError(ErrorCode.MATCH_INVALID_INPUT)
        profile = normalize_match_text(request.profile_text, self.settings, profile=True)
        fingerprint = hashlib.sha256(profile.encode("utf-8")).hexdigest()
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions.begin() as session:
                # Transaction-scoped identity lock handles the first version when
                # no row exists to lock. Hash collisions only serialize unrelated
                # writers; tenant/version UNIQUE indexes remain final DB guards.
                await session.execute(select(func.pg_advisory_xact_lock(candidate_lock_key(request.tenant_id, request.candidate_type, request.external_candidate_id))))
                identity = (AiMatchCandidate.tenant_id == request.tenant_id,
                            AiMatchCandidate.candidate_type == request.candidate_type,
                            AiMatchCandidate.external_candidate_id == request.external_candidate_id)
                existing = await session.scalar(select(AiMatchCandidate).where(*identity, AiMatchCandidate.source_version == request.source_version))
                if existing is not None:
                    if existing.profile_sha256 != fingerprint:
                        raise ExecutionError(ErrorCode.MATCH_CANDIDATE_VERSION_CONFLICT)
                    return CandidateProjectionResult(existing.id, fingerprint, True, existing.is_active)
                await session.execute(update(AiMatchCandidate).where(*identity, AiMatchCandidate.is_active.is_(True)).values(is_active=False, updated_at=utc_now()))
                candidate = AiMatchCandidate(tenant_id=request.tenant_id, candidate_type=request.candidate_type,
                    external_candidate_id=request.external_candidate_id, source_version=request.source_version,
                    display_name=request.display_name, profile_text=profile, profile_sha256=fingerprint, expires_at=request.expires_at)
                session.add(candidate)
                await session.flush()
                return CandidateProjectionResult(candidate.id, fingerprint)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE) from None

    async def deactivate_candidate(self, tenant_id: UUID, external_candidate_id: str) -> bool:
        if external_candidate_id.startswith("cm:"):
            raise ExecutionError(ErrorCode.MATCH_INVALID_INPUT)
        if not external_candidate_id.strip() or len(external_candidate_id) > 128:
            raise ExecutionError(ErrorCode.MATCH_INVALID_INPUT)
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions.begin() as session:
                await session.execute(select(func.pg_advisory_xact_lock(candidate_lock_key(tenant_id, "COMPANY", external_candidate_id))))
                result = await session.execute(update(AiMatchCandidate).where(
                    AiMatchCandidate.tenant_id == tenant_id, AiMatchCandidate.candidate_type == "COMPANY",
                    AiMatchCandidate.external_candidate_id == external_candidate_id,
                    AiMatchCandidate.is_active.is_(True),
                ).values(is_active=False, updated_at=utc_now()))
                return result.rowcount > 0
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE) from None
