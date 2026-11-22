"""The association a verified internal call works for; its transactions then run in that association's scope.

Order: the tenant signed into the service token, the admin route ``/internal/ai/admin/tenants/{tenant_id}/...``, the
``tenant_id`` query parameter, then ``tenant_id`` of the JSON body (bounded by the body-limit middleware). A call
naming no association (platform administration, entitlement-free reads) stays service-wide. Malformed values are
left to request validation, which rejects them before any handler runs."""
import re
from uuid import UUID

from fastapi import Request

_ADMIN_TENANT = re.compile(r"^/internal/ai/admin/tenants/([^/]+)/")


def _tenant(value) -> UUID | None:
    try:
        tenant = UUID(str(value))
    except (TypeError, ValueError, AttributeError):
        return None
    return tenant if tenant.int else None


async def request_tenant(request: Request, call) -> UUID | None:
    if call.tenant_id:
        return _tenant(call.tenant_id)
    if match := _ADMIN_TENANT.match(request.url.path):
        return _tenant(match.group(1))
    if "tenant_id" in request.query_params:
        return _tenant(request.query_params["tenant_id"])
    content_type = request.headers.get("content-type", "").split(";", 1)[0].strip().lower()
    if request.method in {"POST", "PUT", "PATCH"} and content_type == "application/json":
        try:
            body = await request.json()
        except ValueError:
            return None
        if isinstance(body, dict) and "tenant_id" in body:
            return _tenant(body["tenant_id"])
    return None
