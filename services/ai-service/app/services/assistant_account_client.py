"""Exactly one fixed, owner-authorized read, and only after the model selects ACCOUNT."""
from urllib.parse import urlsplit
import httpx
from pydantic import ValidationError
from app.db.base import utc_now
from app.schemas.assistant_account import AssistantAccountContext
from app.services.errors import ErrorCode, ExecutionError
from app.providers.openai_compatible import _shared_client


async def read_account(request, settings):
    if request.owner_tool is None:
        return None
    root = settings.assistant_account_base_url
    if root is None and settings.environment in {'Development', 'Test'}:
        root = 'http://localhost:5301'
    if root is None:
        return None
    try:
        uri = urlsplit(root)
    except ValueError:
        return None
    if (uri.scheme not in {'https', 'http'} or not uri.hostname or uri.username or uri.password
            or uri.path not in {'', '/'} or uri.query or uri.fragment):
        return None
    try:
        # The URL is operator configuration, never from a message or a tool grant.
        # A small bounded read shares a keep-alive pool, with redirects disabled.
        response = await _shared_client(3).post(root.rstrip('/')+'/api/internal/assistant/account-context',
            headers={'X-Assistant-Account-Grant': request.owner_tool.ticket.get_secret_value()})
        if response.status_code != 200 or len(response.content) > settings.internal_max_body_bytes:
            return None
        context = AssistantAccountContext.model_validate_json(response.content)
    except (httpx.HTTPError, ValidationError, ValueError):
        return None
    if (context.tenant_id != request.tenant_id or context.external_actor_id != request.external_actor_id
            or context.company_id != request.owner_tool.company_id
            or not -60 <= (utc_now()-context.observed_at).total_seconds() <= 300):
        raise ExecutionError(ErrorCode.ASSISTANT_INVALID_INPUT)
    return context
