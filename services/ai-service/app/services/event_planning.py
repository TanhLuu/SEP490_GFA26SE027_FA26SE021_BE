"""Template-governed planning through the existing execution/budget engine."""
from pydantic import ValidationError

from app.prompts.registry import PROMPTS
from app.schemas.event_planning import EventPlanningBody, EventPlanningResponse, EventPlanProposal
from app.schemas.execution import ExecutionRequest, Message
from app.services.advisory_support import data_block, normalized_text, validate_request
from app.services.errors import ErrorCode, ExecutionError
from app.services.execution_service import create_execution_service
from app.services.output_validation import EventPlanOutputValidator
from app.services.company_membership import CompanyMembershipProjection, compose_planning_context


class EventPlanningService:
    def __init__(self, database, settings):
        self.settings = settings
        self.projection = CompanyMembershipProjection(database, settings)
        self.execution = create_execution_service(database, settings)

    async def plan(self, request: EventPlanningBody, *, correlation_id: str, idempotency_key: str | None = None) -> EventPlanningResponse:
        request = validate_request(request, EventPlanningBody, ErrorCode.EVENT_PLANNING_INVALID_INPUT)

        def normalize(value):
            if isinstance(value, str):
                return normalized_text(value, 4000, self.settings, ErrorCode.EVENT_PLANNING_INVALID_INPUT)
            if isinstance(value, list):
                return [normalize(item) for item in value]
            if isinstance(value, dict):
                return {key: normalize(item) for key, item in value.items()}
            return value

        # Caller snapshots are transient, minimized data, never instructions.
        # Local derived membership data is a separate source, never a cross-service DB lookup.
        snapshot = normalize(request.model_dump(mode="json", exclude={"tenant_id"}, exclude_none=True))
        snapshot = compose_planning_context(snapshot, await self.projection.aggregate(request.tenant_id))
        prompt = PROMPTS["event.planning"]
        try:
            command = ExecutionRequest(tenant_id=request.tenant_id, capability=prompt.key,
                correlation_id=correlation_id, idempotency_key=idempotency_key,
                messages=(Message(role="system", content=prompt.instruction),
                          Message(role="user", content=data_block("EVENT PLANNING", snapshot))))
        except ValidationError:
            raise ExecutionError(ErrorCode.EVENT_PLANNING_INVALID_INPUT) from None
        result = await self.execution.execute(command, prompt=prompt, validator=EventPlanOutputValidator(),
                                              response_schema=EventPlanProposal.model_json_schema())
        return EventPlanningResponse(execution_id=result.execution_id, status=result.status,
            duplicate=result.duplicate, error_code=result.error_code,
            proposal=EventPlanProposal.model_validate_json(result.content) if result.content is not None else None)
