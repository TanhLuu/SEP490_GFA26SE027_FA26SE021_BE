from typing import Annotated
from uuid import UUID

from fastapi import APIRouter, Depends, Request
from fastapi.encoders import jsonable_encoder
from pydantic import ValidationError

from app.api.dependencies.service_auth import BoundaryError, ServiceCall, require_service_call
from app.prompts.registry import PROMPTS
from app.schemas.advisory import AssistantRequest, EngagementRequest, ExplanationRequest
from app.schemas.context import ContextIngestionRequest
from app.schemas.integration import AssistantBody, CandidateBody, CandidateDeactivationBody, ContextDeactivationBody, EngagementBody, ExplanationBody, RecommendationBody
from app.schemas.matching import CandidateProjectionRequest, MatchRequest
from app.services.candidate_projection import CandidateProjectionService
from app.services.context_ingestion import ContextIngestionService
from app.services.engagement_analysis import create_engagement_analysis_service
from app.services.grounded_assistant import create_grounded_assistant_service
from app.services.recommendation_explanation import create_recommendation_explanation_service
from app.services.recommendation_service import RecommendationService
from app.documents.upload import ingest_uploaded_document, UPLOAD_OPENAPI
from app.schemas.integration import ConversationBody, ConversationCreateBody
from app.services.conversations import ConversationService
from app.schemas.event_planning import EventPlanningBody, EventPlanningResponse
from app.services.event_planning import EventPlanningService
from app.schemas.company_membership import CompanyMembershipSnapshot
from app.services.company_membership import CompanyMembershipProjection
from app.schemas.entitlement import EntitlementSnapshot
from app.services.entitlement import EntitlementProjection

DESCRIPTION = "Internal service-to-service: requires trusted-authority service JWT. Not for browser/frontend. Upstream owning service enforces end-user and tenant authorization."
router = APIRouter(prefix="/internal/ai", tags=["Internal / service-to-service"], dependencies=[Depends(require_service_call)])
Call = Annotated[ServiceCall, Depends(require_service_call)]


@router.put("/entitlements", description=DESCRIPTION + " Platform-only resolved boolean access; no provider or token charge.")
async def sync_entitlement(body: EntitlementSnapshot, request: Request, call: Call):
    if call.subject != "platform-tenant-service":
        raise BoundaryError("AI_AUTH_CALLER_FORBIDDEN", 403)
    result = await EntitlementProjection(request.app.state.database).ingest(body)
    return response(request, call, result)


def command(schema, **values):
    try:
        return schema(**values)
    except ValidationError:
        raise BoundaryError("AI_INVALID_INPUT") from None


def response(request, call, result):
    from fastapi.responses import JSONResponse
    return JSONResponse(jsonable_encoder(result), headers={"X-Correlation-Id":call.correlation_id})


@router.put("/company-memberships", description=DESCRIPTION + " Company-owned, bounded authoritative snapshot; no provider call.")
async def sync_company_membership(body: CompanyMembershipSnapshot, request: Request, call: Call):
    if call.subject != "company-membership-service":
        raise BoundaryError("AI_AUTH_CALLER_FORBIDDEN", 403)
    result = await CompanyMembershipProjection(request.app.state.database, request.app.state.settings).ingest(body)
    return response(request, call, result)


@router.post("/events/plan", description=DESCRIPTION + " Advisory proposal only; human review required. No Event is created. Replay returns metadata with proposal=null.",
             response_model=EventPlanningResponse)
async def plan_event(body: EventPlanningBody, request: Request, call: Call):
    result = await EventPlanningService(request.app.state.database, request.app.state.settings).plan(
        body, correlation_id=call.correlation_id, idempotency_key=call.idempotency_key)
    return response(request, call, result)


@router.put("/context/documents", description=DESCRIPTION)
async def ingest_context(body: ContextIngestionRequest, request: Request, call: Call):
    result = await ContextIngestionService(request.app.state.database, request.app.state.settings).ingest(body)
    return response(request, call, {**jsonable_encoder(result), "source_version":body.source_version})


@router.post("/context/files", description=DESCRIPTION + " TXT/text-PDF/DOCX only; no OCR. Original files are not retained.",
             openapi_extra=UPLOAD_OPENAPI)
async def ingest_file(request: Request, call: Call):
    result, extracted, version = await ingest_uploaded_document(request)
    return response(request, call, {**jsonable_encoder(result), "source_version": version,
        "original_filename": extracted.original_filename, "detected_file_type": extracted.detected_file_type,
        "extracted_character_count": extracted.extracted_character_count, "page_count": extracted.page_count})


@router.post("/context/sources/deactivate", description=DESCRIPTION)
async def deactivate_context(body: ContextDeactivationBody, request: Request, call: Call):
    await ContextIngestionService(request.app.state.database, request.app.state.settings).deactivate_source(body.tenant_id, body.source_type, body.external_source_id)
    return response(request, call, {"is_active":False})


@router.put("/match-candidates", description=DESCRIPTION)
async def ingest_candidate(body: CandidateBody, request: Request, call: Call):
    result = await CandidateProjectionService(request.app.state.database, request.app.state.settings).ingest(command(CandidateProjectionRequest, **body.model_dump(), candidate_type="COMPANY"))
    # The application reports actual persisted activation state; replay must
    # not pretend that a historical projection has been reactivated.
    return response(request, call, {**jsonable_encoder(result), "external_candidate_id":body.external_candidate_id, "source_version":body.source_version})


@router.post("/match-candidates/deactivate", description=DESCRIPTION)
async def deactivate_candidate(body: CandidateDeactivationBody, request: Request, call: Call):
    await CandidateProjectionService(request.app.state.database, request.app.state.settings).deactivate_candidate(body.tenant_id, body.external_candidate_id)
    return response(request, call, {"is_active":False})


@router.post("/recommendations", description=DESCRIPTION)
async def recommend(body: RecommendationBody, request: Request, call: Call):
    result = await RecommendationService(request.app.state.database, request.app.state.settings).recommend(command(MatchRequest, **body.model_dump(), idempotency_key=call.idempotency_key))
    return response(request, call, result)


@router.post("/recommendations/explain", description=DESCRIPTION)
async def explain(body: ExplanationBody, request: Request, call: Call):
    result = await create_recommendation_explanation_service(request.app.state.database, request.app.state.settings).explain(command(ExplanationRequest, **body.model_dump(), correlation_id=call.correlation_id, idempotency_key=call.idempotency_key))
    prompt = PROMPTS["recommendation.explanation"]
    return response(request, call, {**jsonable_encoder(result), "recommendation_result_id":body.recommendation_result_id, "prompt_key":prompt.key, "prompt_version":prompt.version})


@router.post("/assistant/answer", description=DESCRIPTION)
async def answer(body: AssistantBody, request: Request, call: Call):
    result = await create_grounded_assistant_service(request.app.state.database, request.app.state.settings).answer(command(AssistantRequest, **body.model_dump(), correlation_id=call.correlation_id, idempotency_key=call.idempotency_key), service_subject=call.subject)
    # Response DTO deliberately excludes provider/model routing metadata.
    prompt = PROMPTS["assistant.grounded.v2" if body.conversation_id else "assistant.grounded"]
    return response(request, call, {"execution_id":result.execution_id, "duplicate":result.duplicate,
        "status":result.status, "content":result.content, "prompt_key":prompt.key, "prompt_version":prompt.version,
        "retrieved_chunk_count":result.retrieved_chunk_count,
        **({"conversation_id": body.conversation_id, "history_message_count_used": result.history_message_count_used} if body.conversation_id else {})})


@router.post("/conversations", description=DESCRIPTION)
async def create_conversation(body: ConversationCreateBody, request: Request, call: Call):
    result = await ConversationService(request.app.state.database, request.app.state.settings).create(
        body.tenant_id, call.subject, body.external_actor_id, body.expires_at)
    return response(request, call, result)


@router.post("/conversations/{conversation_id}/deactivate", description=DESCRIPTION)
async def deactivate_conversation(conversation_id: UUID, body: ConversationBody, request: Request, call: Call):
    await ConversationService(request.app.state.database, request.app.state.settings).deactivate(
        conversation_id, body.tenant_id, call.subject, body.external_actor_id)
    return response(request, call, {"conversation_id": conversation_id, "is_active": False})


@router.post("/engagement/analyze", description=DESCRIPTION)
async def analyze(body: EngagementBody, request: Request, call: Call):
    result = await create_engagement_analysis_service(request.app.state.database, request.app.state.settings).analyze(command(EngagementRequest, **body.model_dump(), correlation_id=call.correlation_id, idempotency_key=call.idempotency_key))
    prompt = PROMPTS["engagement.analysis"]
    return response(request, call, {**jsonable_encoder(result), "subject_type":body.subject_type,
        "external_subject_id":body.external_subject_id, "subject_version":body.subject_version,
        "prompt_key":prompt.key, "prompt_version":prompt.version})
