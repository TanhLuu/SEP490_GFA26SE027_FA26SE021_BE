import re
from dataclasses import dataclass

from fastapi import Depends, Request
from fastapi.security import HTTPBearer, HTTPAuthorizationCredentials

from app.auth.service_jwt import AuthError
from app.documents.upload import UPLOAD_PATH

bearer = HTTPBearer(auto_error=False, scheme_name="ServiceBearer",
    description="External trusted-authority RS256 backend-service JWT; not a user/browser token.")


def require_admin_subject(request, subject):
    subjects = frozenset(s.strip() for s in request.app.state.settings.admin_service_subjects.split(",") if s.strip())
    if subject not in subjects:
        raise AuthError("AI_AUTH_ADMIN_FORBIDDEN", 403)
    if subject == "platform-tenant-service":
        # Browser administration is delegated only through Platform's dedicated key.
        import jwt
        key_id = request.app.state.settings.platform_entitlement_key_id
        if not key_id or key_id not in request.app.state.service_verifier.keys:
            raise AuthError("AI_AUTH_CONFIGURATION_INVALID", 503)
        token = request.headers.get("Authorization", "").split(" ", 1)[-1]
        if jwt.get_unverified_header(token).get("kid") != key_id:
            raise AuthError("AI_AUTH_ADMIN_FORBIDDEN", 403)


class BoundaryError(Exception):
    def __init__(self, code: str, status: int = 400):
        self.code, self.status = code, status
        super().__init__(code)


@dataclass(frozen=True)
class ServiceCall:
    subject: str
    correlation_id: str
    idempotency_key: str | None
    tenant_id: str | None = None


def single_header(request, name, required=False):
    values = request.headers.getlist(name)
    if not values and not required:
        return None
    if len(values) != 1 or re.fullmatch(r"[A-Za-z0-9._:-]{1,128}", values[0]) is None:
        raise BoundaryError("AI_INVALID_HEADERS")
    return values[0]


async def require_service_call(request: Request, credentials: HTTPAuthorizationCredentials | None = Depends(bearer)) -> ServiceCall:
    if getattr(request.state, "service_call", None) is not None:
        return request.state.service_call
    if not request.headers.get("Authorization"):
        raise AuthError("AI_AUTH_REQUIRED", 401)
    if credentials is None or len(request.headers.getlist("Authorization")) != 1:
        raise AuthError("AI_AUTH_INVALID_TOKEN", 401)
    subject = request.app.state.service_verifier.verify(credentials.credentials)
    if request.url.path == "/internal/ai/entitlements":
        if subject != "platform-tenant-service":
            raise AuthError("AI_AUTH_CALLER_FORBIDDEN", 403)
        # Bind this writer to its dedicated trusted key, not merely to a claimed
        # subject that another trusted service signing key could impersonate.
        import jwt
        kid = request.app.state.settings.platform_entitlement_key_id
        if not kid or kid not in request.app.state.service_verifier.keys:
            raise AuthError("AI_AUTH_CONFIGURATION_INVALID", 503)
        if jwt.get_unverified_header(credentials.credentials).get("kid") != kid:
            raise AuthError("AI_AUTH_CALLER_FORBIDDEN", 403)
    trusted_tenant = None
    if request.url.path == "/internal/ai/engagement/risk":
        import jwt
        from uuid import UUID
        kid = request.app.state.settings.insights_engagement_key_id
        if not kid or kid not in request.app.state.service_verifier.keys:
            raise AuthError("AI_AUTH_CONFIGURATION_INVALID", 503)
        if subject != "insights-audit-service" or jwt.get_unverified_header(credentials.credentials).get("kid") != kid:
            raise AuthError("AI_AUTH_CALLER_FORBIDDEN", 403)
        # Token was fully verified above. Decode only to bind its signed scope/tenant.
        claims = jwt.decode(credentials.credentials, options={"verify_signature": False})
        try:
            trusted_tenant = str(UUID(claims["tenant"]))
            if UUID(trusted_tenant).int == 0 or claims.get("scope") != "ai.engagement.analyze":
                raise ValueError("Invalid scope")
        except (KeyError, ValueError, TypeError, AttributeError):
            raise AuthError("AI_AUTH_CALLER_FORBIDDEN", 403) from None
        single_header(request, "Idempotency-Key", True)
    if request.url.path.startswith("/internal/ai/admin/"):
        require_admin_subject(request, subject)
    correlation = single_header(request, "X-Correlation-Id", True)
    key = single_header(request, "Idempotency-Key")
    request.state.correlation_id = correlation
    is_upload = request.url.path == UPLOAD_PATH and request.method == "POST"
    required_type = "multipart/form-data" if is_upload else "application/json"
    types = request.headers.getlist("content-type")
    if request.method not in {"GET", "HEAD"} and (len(types) != 1 or types[0].split(";", 1)[0].strip().lower() != required_type):
        raise BoundaryError("AI_MULTIPART_REQUIRED" if is_upload else "AI_JSON_REQUIRED", 415)
    request.state.service_call = ServiceCall(subject, correlation, key, trusted_tenant)
    return request.state.service_call
