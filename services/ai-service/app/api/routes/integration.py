from app.application.features.integration.commands import (
    SyncAssociationProfileCommand,
    SyncEntitlementCommand,
    SyncCompanyMembershipCommand,
    IngestContextCommand,
    IngestFileCommand,
    DeactivateContextCommand,
    IngestCandidateCommand,
    DeactivateCandidateCommand,
    RecommendCommand,
    ExplainCommand,
    AnswerCommand,
    CreateConversationCommand,
    DeactivateConversationCommand,
    AnalyzeCommand,
    AnalyzeRiskCommand,
)
from app.application.features.integration.handlers import (
    SyncAssociationProfileCommandHandler,
    SyncEntitlementCommandHandler,
    SyncCompanyMembershipCommandHandler,
    IngestContextCommandHandler,
    IngestFileCommandHandler,
    DeactivateContextCommandHandler,
    IngestCandidateCommandHandler,
    DeactivateCandidateCommandHandler,
    RecommendCommandHandler,
    ExplainCommandHandler,
    AnswerCommandHandler,
    CreateConversationCommandHandler,
    DeactivateConversationCommandHandler,
    AnalyzeCommandHandler,
    AnalyzeRiskCommandHandler,
)
import asyncio
import json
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
from app.documents.upload import UPLOAD_OPENAPI
from app.schemas.integration import ConversationBody, ConversationCreateBody
from app.schemas.integration import ContextDocumentActivationBody, ContextDocumentPurgeBody
from app.services.context_ingestion import ContextIngestionService
from app.services.errors import ExecutionError
from app.schemas.company_membership import CompanyMembershipSnapshot
from app.schemas.entitlement import EntitlementSnapshot
from app.schemas.engagement_risk import EngagementRiskV2Body
from app.schemas.association_knowledge import AssociationProfile

DESCRIPTION = "Internal service-to-service: requires trusted-authority service JWT. Not for browser/frontend. Upstream owning service enforces end-user and tenant authorization."
router = APIRouter(prefix="/internal/ai", tags=["Internal / service-to-service"], dependencies=[Depends(require_service_call)])
Call = Annotated[ServiceCall, Depends(require_service_call)]


@router.put("/association-profiles", description=DESCRIPTION + " Platform-owned public profile projection.")
async def association_profile(body: AssociationProfile, request: Request, call: Call):
    if call.subject != "platform-tenant-service":
        raise BoundaryError("AI_AUTH_CALLER_FORBIDDEN", 403)
    result = await SyncAssociationProfileCommandHandler(request.app.state.database, request.app.state.settings).handle(SyncAssociationProfileCommand(body))
    return response(request, call, result)


@router.put("/entitlements", description=DESCRIPTION + " Platform-only resolved boolean access; no provider or token charge.")
async def sync_entitlement(body: EntitlementSnapshot, request: Request, call: Call):
    if call.subject != "platform-tenant-service":
        raise BoundaryError("AI_AUTH_CALLER_FORBIDDEN", 403)
    result = await SyncEntitlementCommandHandler(request.app.state.database, request.app.state.settings).handle(SyncEntitlementCommand(body))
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
    result = await SyncCompanyMembershipCommandHandler(request.app.state.database, request.app.state.settings).handle(SyncCompanyMembershipCommand(body))
    return response(request, call, result)


@router.put("/context/documents", description=DESCRIPTION)
async def ingest_context(body: ContextIngestionRequest, request: Request, call: Call):
    result = await IngestContextCommandHandler(request.app.state.database, request.app.state.settings).handle(IngestContextCommand(body))
    return response(request, call, {**jsonable_encoder(result), "source_version":body.source_version})


@router.post("/context/files", description=DESCRIPTION + " TXT/text-PDF/DOCX only; no OCR. Original files are not retained.",
             openapi_extra=UPLOAD_OPENAPI)
async def ingest_file(request: Request, call: Call):
    result, extracted, version = await IngestFileCommandHandler().handle(IngestFileCommand(request))
    return response(request, call, {**jsonable_encoder(result), "source_version": version,
        "original_filename": extracted.original_filename, "detected_file_type": extracted.detected_file_type,
        "extracted_character_count": extracted.extracted_character_count, "page_count": extracted.page_count})


@router.post("/context/sources/deactivate", description=DESCRIPTION)
async def deactivate_context(body: ContextDeactivationBody, request: Request, call: Call):
    await DeactivateContextCommandHandler(request.app.state.database, request.app.state.settings).handle(DeactivateContextCommand(body))
    return response(request, call, {"is_active":False})


@router.post("/context/documents/activation", description=DESCRIPTION + " Changes only the specified document/version, never sibling documents.")
async def document_activation(body: ContextDocumentActivationBody, request: Request, call: Call):
    await ContextIngestionService(request.app.state.database, request.app.state.settings).set_document_active(
        body.tenant_id, body.source_type, body.external_source_id, body.external_document_id, body.source_version, body.is_active)
    return response(request, call, {"is_active": body.is_active})


@router.post("/context/documents/purge", description=DESCRIPTION + " Association documents only: permanently removes every"
             " version of one document with its chunks and vectors. Idempotent; never touches sibling documents.")
async def document_purge(body: ContextDocumentPurgeBody, request: Request, call: Call):
    removed = await ContextIngestionService(request.app.state.database, request.app.state.settings).purge_document(
        body.tenant_id, body.source_type, body.external_source_id, body.external_document_id)
    return response(request, call, {"removed_versions": removed})


@router.put("/match-candidates", description=DESCRIPTION)
async def ingest_candidate(body: CandidateBody, request: Request, call: Call):
    result = await IngestCandidateCommandHandler(request.app.state.database, request.app.state.settings).handle(IngestCandidateCommand(command(CandidateProjectionRequest, **body.model_dump(), candidate_type="COMPANY")))
    # The application reports actual persisted activation state; replay must
    # not pretend that a historical projection has been reactivated.
    return response(request, call, {**jsonable_encoder(result), "external_candidate_id":body.external_candidate_id, "source_version":body.source_version})


@router.post("/match-candidates/deactivate", description=DESCRIPTION)
async def deactivate_candidate(body: CandidateDeactivationBody, request: Request, call: Call):
    await DeactivateCandidateCommandHandler(request.app.state.database, request.app.state.settings).handle(DeactivateCandidateCommand(body))
    return response(request, call, {"is_active":False})


@router.post("/recommendations", description=DESCRIPTION)
async def recommend(body: RecommendationBody, request: Request, call: Call):
    result = await RecommendCommandHandler(request.app.state.database, request.app.state.settings).handle(RecommendCommand(command(MatchRequest, **body.model_dump(), idempotency_key=call.idempotency_key)))
    return response(request, call, result)


@router.post("/recommendations/explain", description=DESCRIPTION)
async def explain(body: ExplanationBody, request: Request, call: Call):
    result = await ExplainCommandHandler(request.app.state.database, request.app.state.settings).handle(ExplainCommand(command(ExplanationRequest, **body.model_dump(), correlation_id=call.correlation_id, idempotency_key=call.idempotency_key)))
    prompt = PROMPTS["recommendation.explanation"]
    return response(request, call, {**jsonable_encoder(result), "recommendation_result_id":body.recommendation_result_id, "prompt_key":prompt.key, "prompt_version":prompt.version})


def answer_payload(body: AssistantBody, result) -> dict:
    # Response DTO deliberately excludes provider/model routing metadata.
    prompt = PROMPTS["assistant.grounded.v3"]
    return {"execution_id":result.execution_id, "duplicate":result.duplicate,
        "status":result.status, "content":result.content, "prompt_key":prompt.key, "prompt_version":prompt.version,
        "retrieved_chunk_count":result.retrieved_chunk_count,
        "citations": jsonable_encoder(result.citations), "no_evidence": result.no_evidence,
        **({"conversation_id": body.conversation_id, "history_message_count_used": result.history_message_count_used} if body.conversation_id else {})}


@router.post("/assistant/answer", description=DESCRIPTION)
async def answer(body: AssistantBody, request: Request, call: Call):
    result = await AnswerCommandHandler(request.app.state.database, request.app.state.settings).handle(AnswerCommand(command(AssistantRequest, **body.model_dump(), correlation_id=call.correlation_id, idempotency_key=call.idempotency_key), call.subject))
    return response(request, call, answer_payload(body, result))


def sse(event: str, data) -> bytes:
    return f"event: {event}\ndata: {json.dumps(jsonable_encoder(data), ensure_ascii=False, separators=(',', ':'))}\n\n".encode("utf-8")


@router.post("/assistant/answer/stream", description=DESCRIPTION + " Same contract as /assistant/answer delivered as server-sent events: "
             "`delta` {text} contains only the validated answer, then exactly one `done` (the /assistant/answer body, "
             "whose content replaces the streamed text) or `error` {code}. Errors before the first event are plain HTTP errors.")
async def answer_stream(body: AssistantBody, request: Request, call: Call):
    from fastapi.responses import StreamingResponse
    events: asyncio.Queue = asyncio.Queue()

    async def on_delta(text: str) -> None:
        await events.put(("delta", {"text": text}))

    async def run() -> None:
        try:
            result = await AnswerCommandHandler(request.app.state.database, request.app.state.settings).handle(AnswerCommand(
                command(AssistantRequest, **body.model_dump(), correlation_id=call.correlation_id,
                        idempotency_key=call.idempotency_key), call.subject), on_delta=on_delta)
            await events.put(("done", answer_payload(body, result)))
        except Exception as failure:  # Delivered to the caller as an HTTP error or an `error` event.
            await events.put(("error", failure))

    task = asyncio.create_task(run())
    first = await events.get()
    if first[0] == "error":
        raise first[1]  # Nothing streamed yet: the usual exception handlers produce the HTTP error.

    async def stream():
        item = first
        try:
            while True:
                kind, value = item
                if kind == "error":
                    code = value.code.value if isinstance(value, ExecutionError) else getattr(value, "code", "INTERNAL_ERROR")
                    yield sse("error", {"code": code, **({"max_question_chars": value.max_question_chars} if isinstance(value, ExecutionError) and value.max_question_chars is not None else {})})
                    return
                yield sse(kind, value)
                if kind == "done":
                    return
                item = await events.get()
        finally:
            if not task.done():
                task.cancel()  # The caller left: the execution records a cancellation instead of finishing unseen.

    return StreamingResponse(stream(), media_type="text/event-stream", headers={"X-Correlation-Id": call.correlation_id,
        "Cache-Control": "no-store", "X-Accel-Buffering": "no"})


@router.post("/conversations", description=DESCRIPTION)
async def create_conversation(body: ConversationCreateBody, request: Request, call: Call):
    result = await CreateConversationCommandHandler(request.app.state.database, request.app.state.settings).handle(CreateConversationCommand(body, call.subject))
    return response(request, call, result)


@router.post("/conversations/{conversation_id}/deactivate", description=DESCRIPTION)
async def deactivate_conversation(conversation_id: UUID, body: ConversationBody, request: Request, call: Call):
    await DeactivateConversationCommandHandler(request.app.state.database, request.app.state.settings).handle(DeactivateConversationCommand(conversation_id, body, call.subject))
    return response(request, call, {"conversation_id": conversation_id, "is_active": False})


@router.post("/engagement/analyze", description=DESCRIPTION)
async def analyze(body: EngagementBody, request: Request, call: Call):
    if call.tenant_id != str(body.tenant_id):
        raise BoundaryError("AI_AUTH_CALLER_FORBIDDEN", 403)
    result = await AnalyzeCommandHandler(request.app.state.database, request.app.state.settings).handle(AnalyzeCommand(command(EngagementRequest, **body.model_dump(), correlation_id=call.correlation_id, idempotency_key=call.idempotency_key)))
    prompt = PROMPTS["member.assessment"] if body.subject_type == "MEMBERSHIP_ASSESSMENT" else PROMPTS["engagement.analysis"]
    return response(request, call, {**jsonable_encoder(result), "subject_type":body.subject_type,
        "external_subject_id":body.external_subject_id, "subject_version":body.subject_version,
        "prompt_key":prompt.key, "prompt_version":prompt.version})


@router.post("/engagement/risk/v2", description=DESCRIPTION + " Insights-only; engagement-risk-v3 scores applicable activity signals over thirty days; renewals and private communications are excluded. No LLM/provider/token charge.")
async def analyze_risk_v2(body: EngagementRiskV2Body, request: Request, call: Call):
    if call.tenant_id != str(body.tenant_id):
        raise BoundaryError("AI_AUTH_CALLER_FORBIDDEN", 403)
    result = await AnalyzeRiskCommandHandler(request.app.state.database, request.app.state.settings).handle(
        AnalyzeRiskCommand(body, call.correlation_id, call.idempotency_key))
    return response(request, call, result)


@router.post('/assistant/limits')
async def assistant_limits(request: Request, call: Call):
    if call.subject != 'company-membership-service':
        raise BoundaryError('AI_AUTH_CALLER_FORBIDDEN', 403)
    from app.services.usage_policy import effective_settings
    settings = await effective_settings(request.app.state.database, request.app.state.settings)
    return response(request, call, dict(max_question_chars=settings.assistant_max_input_chars))
