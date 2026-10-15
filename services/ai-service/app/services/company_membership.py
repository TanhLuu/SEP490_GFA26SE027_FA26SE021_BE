"""Derived membership context in the existing candidate projection, never source truth."""
from datetime import timedelta
import hashlib
import json

from sqlalchemy import BigInteger, cast, func, select, text, update
from sqlalchemy.exc import SQLAlchemyError

from app.db.base import utc_now
from app.models import AiMatchCandidate, AiContextSource, AiContextDocument
from app.schemas.context import ContextIngestionRequest
from app.services.context_ingestion import ContextIngestionService
from app.schemas.company_membership import CompanyMembershipSnapshot
from app.services.candidate_projection import candidate_lock_key
from app.services.errors import ErrorCode, ExecutionError
from app.services.matching_validation import normalize_match_text

PREFIX = "cm:"


class CompanyMembershipProjection:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    async def ingest(self, body: CompanyMembershipSnapshot):
        body = CompanyMembershipSnapshot.model_validate(body.model_dump())
        # Normalize every string before persistence; a trusted service still sends untrusted profile text.
        data = body.model_dump(mode="json", exclude={"company_version", "membership_version"})
        for key in ("display_name", "description"):
            if data[key]:
                data[key] = normalize_match_text(data[key], self.settings, profile=True)
        for key in ("industries", "capabilities", "products"):
            data[key] = sorted(set(normalize_match_text(x, self.settings, profile=True) for x in data[key]))
        profile = json.dumps(data, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
        fingerprint = hashlib.sha256(profile.encode()).hexdigest()
        identity = PREFIX + str(body.company_id)
        version = f"cm:{body.membership_id}:{body.membership_version}:{body.company_version}"
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions.begin() as session:
                await session.execute(select(func.pg_advisory_xact_lock(candidate_lock_key(body.tenant_id, "COMPANY", identity))))
                filters = (AiMatchCandidate.tenant_id == body.tenant_id, AiMatchCandidate.external_candidate_id == identity,
                           AiMatchCandidate.candidate_type == "COMPANY")
                latest = await session.scalar(select(AiMatchCandidate).where(*filters).order_by(
                    cast(func.split_part(AiMatchCandidate.source_version, ":", 3), BigInteger).desc(),
                    cast(func.split_part(AiMatchCandidate.source_version, ":", 4), BigInteger).desc()).limit(1))
                if latest:
                    _, member, membership_version, company_version = latest.source_version.split(":")
                    if member != str(body.membership_id):
                        raise ExecutionError(ErrorCode.MATCH_CANDIDATE_VERSION_CONFLICT)
                    old = (int(membership_version), int(company_version))
                    new = (body.membership_version, body.company_version)
                    # Two real concurrency tokens form a vector. Never overwrite either newer component.
                    if any(n < o for n, o in zip(new, old)):
                        return {"status": "STALE_IGNORED", "candidate_id": latest.id, "is_active": latest.is_active}
                    if new == old:
                        if latest.profile_sha256 != fingerprint:
                            raise ExecutionError(ErrorCode.MATCH_CANDIDATE_VERSION_CONFLICT)
                        await self._knowledge(session, body, data, profile, version, latest.is_active)
                        return {"status": "DUPLICATE", "candidate_id": latest.id, "is_active": latest.is_active}
                await session.execute(update(AiMatchCandidate).where(*filters, AiMatchCandidate.is_active.is_(True)).values(is_active=False, updated_at=utc_now()))
                row = AiMatchCandidate(tenant_id=body.tenant_id, candidate_type="COMPANY", external_candidate_id=identity,
                    source_version=version, display_name=data["display_name"], profile_text=profile,
                    profile_sha256=fingerprint, is_active=body.eligible)
                session.add(row)
                await session.flush()
                await self._knowledge(session, body, data, profile, version, body.eligible)
                return {"status": "APPLIED", "candidate_id": row.id, "is_active": row.is_active}
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE) from None

    async def _knowledge(self, session, body, data, profile, version, eligible):
        # Same transaction and monotonic owner versions as the candidate projection.
        # No private profile, inactive membership or historic replay becomes RAG data.
        source_type, identity = "COMPANY_PUBLIC_PROFILE", str(body.company_id)
        if eligible and data["display_name"]:
            expires = utc_now() + timedelta(minutes=5)
            result = await ContextIngestionService(self.database, self.settings).ingest_in_session(session,
                ContextIngestionRequest(tenant_id=body.tenant_id, source_type=source_type,
                    external_source_id=identity, external_document_id="profile", source_version=version,
                    title=data["display_name"], content=profile, expires_at=expires))
            await session.execute(update(AiContextDocument).where(AiContextDocument.id == result.document_id).values(expires_at=expires))
        await session.execute(update(AiContextSource).where(AiContextSource.tenant_id == body.tenant_id,
            AiContextSource.source_type == source_type, AiContextSource.external_source_id == identity)
            .values(is_active=bool(eligible and data["display_name"]), updated_at=utc_now()))

    async def aggregate(self, tenant_id):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE)
        # SQL groups all eligible members without loading individual profiles or company names.
        scope = "tenant_id=:tenant AND candidate_type='COMPANY' AND external_candidate_id LIKE 'cm:%' AND is_active AND (expires_at IS NULL OR expires_at > now())"
        try:
            async with self.database.sessions.begin() as session:
                await session.execute(text("SET TRANSACTION ISOLATION LEVEL REPEATABLE READ, READ ONLY"))
                count = await session.scalar(text(f"SELECT count(*) FROM ai_match_candidates WHERE {scope}"), {"tenant":tenant_id})
                if not count:
                    return None
                result = {"source":"CompanyMembership local projection (advisory, last synchronized state)",
                          "active_member_count":count}
                for field in ("industries", "capabilities", "products"):
                    rows = (await session.execute(text(f"""
                        WITH members AS MATERIALIZED (SELECT profile_text::jsonb AS profile FROM ai_match_candidates WHERE {scope})
                        SELECT value AS label, count(*) AS count FROM members,
                        LATERAL jsonb_array_elements_text(profile->'{field}') AS value
                        GROUP BY value ORDER BY count(*) DESC, value COLLATE "C" LIMIT 20
                    """), {"tenant":tenant_id})).all()
                    result[field] = [{"label":label,"count":number} for label, number in rows]
                # UTF-8 bound, independent of tenant size. Keep totals; trim least-frequent labels first.
                while len(json.dumps(result, ensure_ascii=False).encode()) > 6000:
                    key = max(("industries", "capabilities", "products"), key=lambda k:len(result[k]))
                    result[key].pop()
                return result
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE) from None


def compose_planning_context(snapshot, aggregate):
    if aggregate is None:
        return snapshot
    composed = {**snapshot, "local_company_membership":aggregate}
    if len(json.dumps(composed, ensure_ascii=False).encode()) > 24000:
        raise ExecutionError(ErrorCode.EVENT_PLANNING_INVALID_INPUT)
    return composed
