"""``POST /api/internal/tenant-storage/{tenant_id}``: Platform makes the association's AI storage ready before activation.

Idempotent. Shared storage is always ready (``SHARED``); Isolated creates or upgrades the association schema and
answers ``READY`` only when complete. Machine-only: the Gateway blocks /api/internal, and the caller must present a
Platform machine token (RS256, ``AI_PLATFORM_STORAGE_*`` trust, audience ai-service, scope
ai.tenant-storage.manage) whose signed tenant is the association in the path."""
import logging
from functools import lru_cache
from uuid import UUID

import jwt
from cryptography.hazmat.primitives.asymmetric.rsa import RSAPublicKey
from cryptography.hazmat.primitives.serialization import load_pem_public_key
from fastapi import APIRouter, Request

from app.api.errors import safe_error
from sqlalchemy import text

from app.db.tenancy import REGISTRY, system_scope
from app.db.tenant_storage import TenantSchemaProvisioner, head_revision

router = APIRouter(include_in_schema=False)
log = logging.getLogger(__name__)
AUDIENCE, SCOPE, SUBJECT = "ai-service", "ai.tenant-storage.manage", "platform-tenant-service"


class StorageAuthError(Exception):
    def __init__(self, code: str, status: int):
        self.code, self.status = code, status
        super().__init__(code)


@lru_cache(maxsize=4)
def _public_key(path: str) -> RSAPublicKey:
    with open(path, "rb") as stream:
        material = stream.read(16385)
    if len(material) > 16384 or b"PRIVATE KEY" in material:
        raise ValueError("Invalid public material")
    key = load_pem_public_key(material)
    if not isinstance(key, RSAPublicKey) or key.key_size < 2048:
        raise ValueError("Invalid verification key")
    return key


def verify_platform_call(request: Request, tenant: UUID) -> None:
    settings = request.app.state.settings
    issuer, kid, path = settings.platform_storage_issuer, settings.platform_storage_key_id, settings.platform_storage_public_key_path
    if not issuer or not kid or not path:
        raise StorageAuthError("AI_AUTH_CONFIGURATION_INVALID", 503)
    try:
        key = _public_key(path)
    except (OSError, ValueError, TypeError):
        raise StorageAuthError("AI_AUTH_CONFIGURATION_INVALID", 503) from None
    values = request.headers.getlist("Authorization")
    if not values:
        raise StorageAuthError("AI_AUTH_REQUIRED", 401)
    if len(values) != 1 or not values[0].startswith("Bearer ") or len(values[0]) > 8199:
        raise StorageAuthError("AI_AUTH_INVALID_TOKEN", 401)
    token = values[0][7:]
    try:
        header = jwt.get_unverified_header(token)
        if header.get("alg") != "RS256" or header.get("kid") != kid or header.get("typ") != "JWT" or header.get("crit"):
            raise ValueError("Unsupported header")
        claims = jwt.decode(token, key, algorithms=["RS256"], issuer=issuer, audience=AUDIENCE, leeway=15,
                            options={"require": ["iss", "aud", "sub", "service", "scope", "tenant_id", "iat", "nbf", "exp", "jti"], "strict_aud": True})
        if claims["sub"] != SUBJECT or claims["service"] != SUBJECT or "sid" in claims or "sst" in claims:
            raise ValueError("Invalid service identity")
        if any(type(claims[name]) is not int for name in ("iat", "nbf", "exp")) or claims["nbf"] != claims["iat"] or not 0 < claims["exp"] - claims["iat"] <= 300:
            raise ValueError("Invalid lifetime")
        if UUID(claims["jti"]).int == 0 or not isinstance(claims["scope"], str) or SCOPE not in claims["scope"].split(" "):
            raise ValueError("Invalid scope")
        signed = UUID(claims["tenant_id"])
    except (jwt.PyJWTError, ValueError, TypeError, AttributeError, KeyError):
        raise StorageAuthError("AI_AUTH_INVALID_TOKEN", 401) from None
    if signed != tenant:
        raise StorageAuthError("AI_AUTH_CALLER_FORBIDDEN", 403)


@router.post("/api/internal/tenant-storage/{tenant_id}")
async def ensure_storage(tenant_id: UUID, request: Request):
    try:
        if tenant_id.int == 0:
            raise StorageAuthError("AI_AUTH_CALLER_FORBIDDEN", 403)
        verify_platform_call(request, tenant_id)
    except StorageAuthError as failure:
        return safe_error(request, failure.code, failure.status)
    database, settings = request.app.state.database, request.app.state.settings
    if not database.schemas.isolated:
        return {"tenant_id": tenant_id, "status": "SHARED"}
    if settings.connection_string is None:
        return safe_error(request, "AI_TENANT_STORAGE_UNAVAILABLE", 503)
    try:
        state = await TenantSchemaProvisioner(settings.connection_string.get_secret_value(), database.schemas).ensure(tenant_id)
    except Exception as error:
        # Platform retries; the registry keeps the failure code. No SQL or connection detail leaves the service.
        log.warning("tenant_storage_failed tenant=%s code=%s", tenant_id, getattr(error, "code", "AI_TENANT_SCHEMA_MIGRATION_FAILED"))
        return safe_error(request, "AI_TENANT_STORAGE_UNAVAILABLE", 503)
    return {"tenant_id": tenant_id, "status": state.status, "schema_version": state.revision}


@router.get("/api/internal/tenant-storage/{tenant_id}")
async def storage_status(tenant_id: UUID, request: Request):
    """Read-only state for the Super Admin view: SHARED, MISSING, PROVISIONING, READY or FAILED; never creates anything."""
    try:
        if tenant_id.int == 0:
            raise StorageAuthError("AI_AUTH_CALLER_FORBIDDEN", 403)
        verify_platform_call(request, tenant_id)
    except StorageAuthError as failure:
        return safe_error(request, failure.code, failure.status)
    database = request.app.state.database
    if not database.schemas.isolated:
        return {"tenant_id": tenant_id, "status": "SHARED"}
    try:
        with system_scope():
            async with database.sessions() as session:
                row = (await session.execute(text(f"SELECT status, applied_revision, failure_code, updated_at FROM {REGISTRY} WHERE tenant_id = :tenant"),
                                             {"tenant": tenant_id})).first()
    except Exception:
        return safe_error(request, "AI_TENANT_STORAGE_UNAVAILABLE", 503)
    latest = head_revision()
    if row is None:
        return {"tenant_id": tenant_id, "status": "MISSING", "schema_version": None, "latest_version": latest, "failure_code": None, "updated_at": None}
    return {"tenant_id": tenant_id, "status": row.status, "schema_version": row.applied_revision, "latest_version": latest,
            "failure_code": row.failure_code, "updated_at": row.updated_at}
