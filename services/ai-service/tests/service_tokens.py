"""Ephemeral signing harness; production receives PUBLIC material only."""
from dataclasses import dataclass, field
from time import time
from uuid import uuid4

import jwt
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import rsa

from app.core.config import Settings

INTERNAL_PATHS = {
    "/internal/ai/association-profiles":"put",
    "/internal/ai/entitlements":"put",
    "/internal/ai/company-memberships":"put",
    "/internal/ai/conversations":"post",
    "/internal/ai/conversations/{conversation_id}/deactivate":"post",
    "/internal/ai/context/files":"post",
    "/internal/ai/context/documents/activation":"post",
    "/internal/ai/context/documents/purge":"post",
    "/internal/ai/context/documents":"put",
    "/internal/ai/context/sources/deactivate":"post",
    "/internal/ai/match-candidates":"put",
    "/internal/ai/match-candidates/deactivate":"post",
    "/internal/ai/recommendations":"post",
    "/internal/ai/recommendations/explain":"post",
    "/internal/ai/assistant/answer":"post", "/internal/ai/assistant/answer/stream":"post",
    "/internal/ai/engagement/analyze":"post",
    "/internal/ai/engagement/risk/v2":"post",
}

ADMIN_PATHS = {
    '/internal/ai/admin/cache': ('get',),
    '/internal/ai/admin/cache/reset': ('post',),
    '/internal/ai/admin/usage-policy': ('get', 'put'),
    "/internal/ai/admin/token-usage/reset": ("post",),
    "/internal/ai/admin/providers/{provider_code}/available-models": ("get",),
    "/internal/ai/admin/statistics": ("get",),
    "/internal/ai/admin/tenants/{tenant_id}/model-policy": ("get",),
    "/internal/ai/admin/providers/{provider_code}/test": ("post",),
    "/internal/ai/admin/models/{model_code}/test": ("post",),
    "/internal/ai/admin/adapters": ("get",),
    "/internal/ai/admin/providers": ("get",),
    "/internal/ai/admin/providers/{provider_code}": ("put", "delete"),
    "/internal/ai/admin/models": ("get",),
    "/internal/ai/admin/models/{model_code}": ("put", "delete"),
    "/internal/ai/admin/tenants/{tenant_id}/token-usage": ("get",),
}


@dataclass
class ServiceTokens:
    public_path: object
    key: object = field(default_factory=lambda: rsa.generate_private_key(public_exponent=65537, key_size=2048), repr=False)
    subject: str = "test-b2b-networking-service"
    kid: str = "controlled-service-key"

    def __post_init__(self):
        self.public_path.write_bytes(self.key.public_key().public_bytes(serialization.Encoding.PEM, serialization.PublicFormat.SubjectPublicKeyInfo))

    def settings(self, environment="Test", connection=None, **extra):
        # Context writes also need a tenant_id claim matching the body (see tenant_token).
        extra.setdefault("AI_CONTEXT_WRITER_SERVICE_SUBJECTS", self.subject)
        return Settings(_env_file=None, AI_ENVIRONMENT=environment, ConnectionStrings__DefaultConnection=connection,
            AI_IAM_ISSUER="https://localhost:5100", AI_IAM_AUDIENCE="bizconnect.local",
            AI_IAM_EXPECTED_KID=self.kid, AI_IAM_PUBLIC_KEY_PATH=str(self.public_path),
            AI_ALLOWED_SERVICE_SUBJECTS=extra.pop("AI_ALLOWED_SERVICE_SUBJECTS", self.subject), **extra)

    def tenant_token(self, tenant, **changes):
        """Service token bound to one tenant, as required for /internal/ai/context/* writes."""
        return self.token(changes={"tenant_id": str(tenant), **changes})

    def token(self, *, changes=None, headers=None, omit=(), signer=None, algorithm="RS256"):
        now=int(time())
        claims={"iss":"https://localhost:5100", "aud":"bizconnect.local", "sub":self.subject, "service":self.subject,
            "iat":now, "nbf":now, "exp":now+120, "jti":str(uuid4())}
        claims.update(changes or {})
        for name in omit:claims.pop(name,None)
        return jwt.encode(claims, signer if signer is not None else self.key, algorithm=algorithm, headers={"kid":self.kid,"typ":"JWT",**(headers or {})})
