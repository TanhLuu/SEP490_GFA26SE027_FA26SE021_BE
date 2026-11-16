import time
from uuid import uuid4

import jwt
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import rsa
from fastapi.testclient import TestClient

from app.core.config import Settings
from app.main import create_app


def test_it_ai_003_actual_http_verifies_signature_caller_and_signed_tenant(tmp_path):
    """IT-AI-003: No auth dependency override; invalid identities stop before a model/database call."""
    key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
    public_file = tmp_path / "fixture-public.pem"
    public_file.write_bytes(key.public_key().public_bytes(serialization.Encoding.PEM, serialization.PublicFormat.SubjectPublicKeyInfo))
    settings = Settings(_env_file=None, AI_ENVIRONMENT="Test", AI_IAM_ISSUER="https://fixture.invalid",
        AI_IAM_AUDIENCE="fixture-ai", AI_IAM_EXPECTED_KID="fixture-key", AI_IAM_PUBLIC_KEY_PATH=str(public_file),
        AI_ALLOWED_SERVICE_SUBJECTS="company-membership-service", AI_COMPANY_CONTEXT_KEY_ID="fixture-key",
        AI_REDIS_CACHE_ENABLED=False, AI_GRPC_ENABLED=False, AI_MAINTENANCE_ENABLED=False,
        ConnectionStrings__DefaultConnection=None)
    tenant = uuid4()
    def token(**changes):
        now = int(time.time())
        claims = dict(iss="https://fixture.invalid", aud="fixture-ai", sub="company-membership-service", service="company-membership-service", iat=now, nbf=now, exp=now+60, jti=str(uuid4()), tenant_id=str(tenant))
        claims.update(changes)
        return jwt.encode(claims, key, algorithm="RS256", headers={"kid":"fixture-key", "typ":"JWT"})
    with TestClient(create_app(settings)) as client:
        body = {"tenant_id":str(tenant)}
        assert client.post("/internal/ai/assistant/answer", json=body).status_code == 401
        def send(bearer, value=body):
            return client.post("/internal/ai/assistant/answer", json=value, headers={"Authorization":"Bearer "+bearer,"X-Correlation-Id":"integration"})
        assert send(token(iss="https://wrong.invalid")).status_code == 401
        assert send(token(sub="untrusted-service", service="untrusted-service")).status_code == 403
        assert send(token(sid=str(uuid4()))).status_code == 401
        assert send(token(), {"tenant_id":str(uuid4())}).status_code == 403
        # Valid signed identity reaches body validation, proving negative controls are not blanket denials.
        assert send(token()).status_code == 422
