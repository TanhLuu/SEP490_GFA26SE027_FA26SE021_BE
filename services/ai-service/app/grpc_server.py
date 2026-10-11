"""gRPC server for BizConnect internal service-to-service communication."""
from datetime import datetime
import logging
import json
from uuid import UUID

import grpc
from pydantic import ValidationError

from app.auth.service_jwt import AuthError, ServiceJwtVerifier
from app.core.config import Settings
from app.db.session import Database
from app.grpc_gen import ai_service_pb2, ai_service_pb2_grpc
from app.application.features.integration.commands import (
    SyncEntitlementCommand,
    SyncCompanyMembershipCommand,
    PlanEventCommand,
    AnalyzeRiskCommand,
)
from app.application.features.integration.handlers import (
    SyncEntitlementCommandHandler,
    SyncCompanyMembershipCommandHandler,
    PlanEventCommandHandler,
    AnalyzeRiskCommandHandler,
)
from app.schemas.entitlement import EntitlementSnapshot
from app.schemas.company_membership import CompanyMembershipSnapshot
from app.schemas.event_planning import EventPlanningBody
from app.schemas.engagement_risk import EngagementRiskBody

from app.api.errors import domain_status
from app.services.errors import ExecutionError

logger = logging.getLogger(__name__)


class AiInternalServicer(ai_service_pb2_grpc.AiInternalServiceServicer):
    def __init__(self, database: Database, settings: Settings, verifier: ServiceJwtVerifier):
        self.database = database
        self.settings = settings
        self.verifier = verifier

    async def _authenticate(self, context, expected_subject=None, required_kid=None,
                            required_scope=None, tenant_id=None, company_id=None):
        import jwt
        import re
        metadata = list(context.invocation_metadata())
        def single(name, required=False):
            values = [v for k, v in metadata if k.lower() == name]
            if not values and not required:
                return None
            if len(values) != 1 or not isinstance(values[0], str):
                return False
            return values[0]
        header = single("authorization", True)
        if header is None or header is False:
            await context.abort(grpc.StatusCode.UNAUTHENTICATED, "AI_AUTH_REQUIRED")
        if not header.startswith("Bearer ") or not header[7:].strip():
            await context.abort(grpc.StatusCode.UNAUTHENTICATED, "AI_AUTH_INVALID_TOKEN")
        token = header[7:].strip()
        try:
            subject = self.verifier.verify(token)
        except AuthError as err:
            status = grpc.StatusCode.PERMISSION_DENIED if err.status == 403 else grpc.StatusCode.UNAVAILABLE if err.status == 503 else grpc.StatusCode.UNAUTHENTICATED
            await context.abort(status, err.code)
        if expected_subject and subject != expected_subject:
            await context.abort(grpc.StatusCode.PERMISSION_DENIED, "AI_AUTH_CALLER_FORBIDDEN")
        if required_kid is not None:
            if not required_kid or required_kid not in self.verifier.keys:
                await context.abort(grpc.StatusCode.UNAVAILABLE, "AI_AUTH_CONFIGURATION_INVALID")
            if jwt.get_unverified_header(token).get("kid") != required_kid:
                await context.abort(grpc.StatusCode.PERMISSION_DENIED, "AI_AUTH_CALLER_FORBIDDEN")
        if required_scope:
            claims = jwt.decode(token, options={"verify_signature": False})  # Signature/issuer/audience already verified.
            try:
                if claims.get("scope") != required_scope or UUID(claims["tenant"]).int == 0 or UUID(claims["tenant"]) != UUID(tenant_id):
                    raise ValueError()
                if "company_id" in claims and (not company_id or UUID(claims["company_id"]) != UUID(company_id)):
                    raise ValueError()
            except (KeyError, ValueError, TypeError, AttributeError):
                await context.abort(grpc.StatusCode.PERMISSION_DENIED, "AI_AUTH_CALLER_FORBIDDEN")
        correlation = single("x-correlation-id", True)
        idempotency = single("idempotency-key", bool(required_scope))
        for value in (correlation, idempotency):
            if value is False or value is not None and re.fullmatch(r"[A-Za-z0-9._:-]{1,128}", value) is None:
                await context.abort(grpc.StatusCode.INVALID_ARGUMENT, "AI_INVALID_HEADERS")
        if not correlation or required_scope and not idempotency:
            await context.abort(grpc.StatusCode.INVALID_ARGUMENT, "AI_INVALID_HEADERS")
        return subject, token, correlation, idempotency

    async def SyncEntitlements(self, request: ai_service_pb2.SyncEntitlementsRequest, context: grpc.ServicerContext):
        kid = self.settings.platform_entitlement_key_id or ""
        await self._authenticate(context, expected_subject="platform-tenant-service", required_kid=kid)

        try:
            snapshot = EntitlementSnapshot(
                tenant_id=UUID(request.tenant_id),
                capability_code=request.capability_code,
                is_entitled=request.is_entitled,
                effective_from=datetime.fromisoformat(request.effective_from) if request.effective_from else None,
                effective_until=datetime.fromisoformat(request.effective_until) if request.effective_until else None,
                source_subscription_id=UUID(request.source_subscription_id) if request.source_subscription_id else None,
                source_plan_version_id=UUID(request.source_plan_version_id) if request.source_plan_version_id else None,
                source_revision=request.source_revision,
                source_evaluated_at=datetime.fromisoformat(request.source_evaluated_at),
                ai_models=json.loads(request.ai_models_json) if request.HasField("ai_models_json") else None,
                ai_token_policy=json.loads(request.ai_token_policy_json) if request.HasField("ai_token_policy_json") else None,
            )
            await SyncEntitlementCommandHandler(self.database, self.settings).handle(SyncEntitlementCommand(snapshot))
            return ai_service_pb2.SyncEntitlementsResponse(success=True, message="Entitlements synchronized successfully", model_policy_applied=request.HasField("ai_models_json"), token_policy_applied=request.HasField("ai_token_policy_json"))
        except grpc.RpcError:
            raise
        except ExecutionError as error:
            status = domain_status(error.code)
            rpc_status = {400: grpc.StatusCode.INVALID_ARGUMENT, 403: grpc.StatusCode.PERMISSION_DENIED,
                404: grpc.StatusCode.NOT_FOUND, 409: grpc.StatusCode.FAILED_PRECONDITION,
                422: grpc.StatusCode.INVALID_ARGUMENT, 429: grpc.StatusCode.RESOURCE_EXHAUSTED}.get(status, grpc.StatusCode.INTERNAL)
            await context.abort(rpc_status, error.code.value)
        except (ValueError, ValidationError):
            logger.warning("sync_entitlements_invalid")
            await context.abort(grpc.StatusCode.INVALID_ARGUMENT, "AI_INVALID_INPUT")
        except Exception as e:
            logger.error("sync_entitlements_error")
            await context.abort(grpc.StatusCode.INTERNAL, "AI_INTERNAL_ERROR")

    async def SyncCompanyMembership(self, request: ai_service_pb2.SyncCompanyMembershipRequest, context: grpc.ServicerContext):
        await self._authenticate(context, expected_subject="company-membership-service")

        try:
            snapshot = CompanyMembershipSnapshot(
                tenant_id=UUID(request.tenant_id),
                company_id=UUID(request.company_id),
                membership_id=UUID(request.membership_id),
                company_version=request.company_version,
                membership_version=request.membership_version,
                eligible=request.eligible,
                display_name=request.display_name or None,
                description=request.description or None,
                industries=list(request.industries),
                capabilities=list(request.capabilities),
                products=list(request.products),
            )
            await SyncCompanyMembershipCommandHandler(self.database, self.settings).handle(SyncCompanyMembershipCommand(snapshot))
            return ai_service_pb2.SyncCompanyMembershipResponse(success=True, message="Membership synchronized successfully")
        except grpc.RpcError:
            raise
        except ExecutionError as error:
            status = domain_status(error.code)
            rpc_status = {400: grpc.StatusCode.INVALID_ARGUMENT, 403: grpc.StatusCode.PERMISSION_DENIED,
                404: grpc.StatusCode.NOT_FOUND, 409: grpc.StatusCode.FAILED_PRECONDITION,
                422: grpc.StatusCode.INVALID_ARGUMENT, 429: grpc.StatusCode.RESOURCE_EXHAUSTED}.get(status, grpc.StatusCode.INTERNAL)
            await context.abort(rpc_status, error.code.value)
        except (ValueError, ValidationError):
            logger.warning("sync_company_membership_invalid")
            await context.abort(grpc.StatusCode.INVALID_ARGUMENT, "AI_INVALID_INPUT")
        except Exception as e:
            logger.error("sync_company_membership_error")
            await context.abort(grpc.StatusCode.INTERNAL, "AI_INTERNAL_ERROR")

    async def ProposeEventPlan(self, request: ai_service_pb2.ProposeEventPlanRequest, context: grpc.ServicerContext):
        _, _, correlation_id, idempotency_key = await self._authenticate(context)

        try:
            body = EventPlanningBody(
                tenant_id=UUID(request.tenant_id),
                objective=request.objective,
                event_format=request.event_format or "UNSPECIFIED",
                preferred_period=request.preferred_period or None,
                expected_attendees=request.expected_attendees if request.HasField("expected_attendees") else None,
                constraints=list(request.constraints),
                audience_hints=list(request.audience_hints),
            )
            if not idempotency_key or request.correlation_id and request.correlation_id != correlation_id or request.idempotency_key and request.idempotency_key != idempotency_key:
                await context.abort(grpc.StatusCode.INVALID_ARGUMENT, "AI_INVALID_HEADERS")
            corr = correlation_id
            idem = idempotency_key
            result = await PlanEventCommandHandler(self.database, self.settings).handle(PlanEventCommand(body, corr, idem))

            proposal = result.proposal
            response = ai_service_pb2.ProposeEventPlanResponse(
                execution_id=str(result.execution_id),
                status=result.status.value if hasattr(result.status, "value") else str(result.status),
                duplicate=result.duplicate,
                proposal_title=proposal.title if proposal else "",
                proposal_summary=proposal.summary if proposal else "",
                recommended_topics=list(proposal.recommended_topics) if proposal else [],
                planning_checklist=list(proposal.planning_checklist) if proposal else [],
                risks=list(proposal.risks) if proposal else [],
                proposal_rationale=proposal.rationale if proposal else "",
                error_code=result.error_code or "",
                prompt_key=result.prompt_key, prompt_version=result.prompt_version,
                advisory=result.advisory, human_review_required=result.human_review_required,
            )
            if proposal and proposal.agenda:
                for item in proposal.agenda:
                    response.agenda.add(
                        title=item.title,
                        description=item.description or "",
                        duration_minutes=item.duration_minutes or 0,
                    )
            if proposal and proposal.target_audience:
                for aud in proposal.target_audience:
                    response.target_audience.add(
                        segment=aud.segment,
                        reason=aud.reason,
                    )
            return response
        except grpc.RpcError:
            raise
        except ExecutionError as error:
            status = domain_status(error.code)
            rpc_status = {400: grpc.StatusCode.INVALID_ARGUMENT, 403: grpc.StatusCode.PERMISSION_DENIED,
                404: grpc.StatusCode.NOT_FOUND, 409: grpc.StatusCode.FAILED_PRECONDITION,
                422: grpc.StatusCode.INVALID_ARGUMENT, 429: grpc.StatusCode.RESOURCE_EXHAUSTED}.get(status, grpc.StatusCode.INTERNAL)
            await context.abort(rpc_status, error.code.value)
        except (ValueError, ValidationError):
            logger.warning("propose_event_plan_invalid")
            await context.abort(grpc.StatusCode.INVALID_ARGUMENT, "AI_INVALID_INPUT")
        except Exception as e:
            logger.error("propose_event_plan_error")
            await context.abort(grpc.StatusCode.INTERNAL, "AI_INTERNAL_ERROR")

    async def AnalyzeEngagementRisk(self, request: ai_service_pb2.AnalyzeEngagementRiskRequest, context: grpc.ServicerContext):
        kid = self.settings.insights_engagement_key_id or ""
        _, _, correlation_id, idempotency_key = await self._authenticate(context, expected_subject="insights-audit-service", required_kid=kid,
            required_scope="ai.engagement.analyze", tenant_id=request.tenant_id, company_id=request.company_id)

        try:
            body = EngagementRiskBody(
                tenant_id=UUID(request.tenant_id),
                company_id=UUID(request.company_id),
                membership_id=UUID(request.membership_id),
                membership_active=request.membership_active,
                attended_events=request.attended_events,
                responded_surveys=request.responded_surveys,
                window_start=datetime.fromisoformat(request.window_start),
                window_end=datetime.fromisoformat(request.window_end),
                membership_captured_at=datetime.fromisoformat(request.membership_captured_at),
                activity_captured_at=datetime.fromisoformat(request.activity_captured_at),
            )
            if not idempotency_key or request.correlation_id and request.correlation_id != correlation_id or request.idempotency_key and request.idempotency_key != idempotency_key:
                await context.abort(grpc.StatusCode.INVALID_ARGUMENT, "AI_INVALID_HEADERS")
            corr = correlation_id
            idem = idempotency_key
            result = await AnalyzeRiskCommandHandler(self.database, self.settings).handle(AnalyzeRiskCommand(body, corr, idem))

            return ai_service_pb2.AnalyzeEngagementRiskResponse(
                tenant_id=str(result.tenant_id),
                company_id=str(result.company_id),
                membership_id=str(result.membership_id),
                score=float(result.score),
                risk_level=result.risk_level,
                explanation_summary=result.explanation_summary,
                calculated_at=result.calculated_at.isoformat(),
                calculation_version=result.calculation_version,
                analysis_id=str(result.analysis_id),
                duplicate=result.duplicate,
            )
        except grpc.RpcError:
            raise
        except ExecutionError as error:
            status = domain_status(error.code)
            rpc_status = {400: grpc.StatusCode.INVALID_ARGUMENT, 403: grpc.StatusCode.PERMISSION_DENIED,
                404: grpc.StatusCode.NOT_FOUND, 409: grpc.StatusCode.FAILED_PRECONDITION,
                422: grpc.StatusCode.INVALID_ARGUMENT, 429: grpc.StatusCode.RESOURCE_EXHAUSTED}.get(status, grpc.StatusCode.INTERNAL)
            await context.abort(rpc_status, error.code.value)
        except (ValueError, ValidationError):
            logger.warning("analyze_engagement_risk_invalid")
            await context.abort(grpc.StatusCode.INVALID_ARGUMENT, "AI_INVALID_INPUT")
        except Exception as e:
            logger.error("analyze_engagement_risk_error")
            await context.abort(grpc.StatusCode.INTERNAL, "AI_INTERNAL_ERROR")


async def create_grpc_server(database: Database, settings: Settings, verifier: ServiceJwtVerifier) -> grpc.aio.Server:
    server = grpc.aio.server()
    ai_service_pb2_grpc.add_AiInternalServiceServicer_to_server(
        AiInternalServicer(database, settings, verifier), server
    )
    port = settings.grpc_port
    if settings.grpc_tls_cert_path and settings.grpc_tls_key_path:
        from pathlib import Path
        certificate = Path(settings.grpc_tls_cert_path).read_bytes()
        private_key = Path(settings.grpc_tls_key_path).read_bytes()
        bound = server.add_secure_port(f"0.0.0.0:{port}", grpc.ssl_server_credentials(((private_key, certificate),)))
    elif settings.environment == "Development" and settings.grpc_allow_development_http:
        bound = server.add_insecure_port(f"0.0.0.0:{port}")
    else:
        raise RuntimeError("AI_GRPC_TLS_NOT_CONFIGURED")
    if not bound:
        raise RuntimeError("AI_GRPC_BIND_FAILED")
    return server
