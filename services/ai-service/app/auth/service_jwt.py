"""AI consumer trust contract. Never treat an IAM account JWT as a service JWT."""
import re
from dataclasses import dataclass, field

import jwt
from cryptography.exceptions import UnsupportedAlgorithm
from cryptography.hazmat.primitives.serialization import load_pem_public_key
from cryptography.hazmat.primitives.asymmetric.rsa import RSAPublicKey

from app.core.config import Settings


class AuthError(Exception):
    def __init__(self, code: str, status: int):
        self.code, self.status = code, status
        super().__init__(code)


@dataclass(frozen=True)
class ServiceJwtVerifier:
    issuer: str
    audience: str
    kid: str
    subjects: frozenset[str]
    key: RSAPublicKey | None = field(repr=False)

    @classmethod
    def from_settings(cls, settings: Settings):
        try:
            production = settings.environment == "Production"
            issuer = settings.iam_issuer if production else settings.iam_issuer or "https://localhost:5100"
            audience = settings.iam_audience if production else settings.iam_audience or "bizconnect.local"
            subjects = frozenset(s.strip() for s in settings.allowed_service_subjects.split(",") if s.strip())
            supplied = any((settings.iam_expected_kid, settings.iam_public_key_path, settings.allowed_service_subjects))
            if not supplied and not production:
                return cls(issuer, audience, "", frozenset(), None)
            if not issuer or not issuer.strip() or not audience or not audience.strip() or not subjects or not settings.iam_expected_kid or not settings.iam_public_key_path:
                raise ValueError("Incomplete trust")
            if any(re.fullmatch(r"[A-Za-z0-9._:-]{1,100}", s) is None for s in subjects):
                raise ValueError("Invalid allowlist")
            if any(c.isspace() for c in settings.iam_expected_kid) or not settings.iam_expected_kid.strip():
                raise ValueError("Invalid key identity")
            with open(settings.iam_public_key_path, "rb") as stream:
                material = stream.read(16385)
            if len(material) > 16384:
                raise ValueError("Key oversized")
            key = load_pem_public_key(material)  # Rejects private-key PEM.
            if not isinstance(key, RSAPublicKey) or key.key_size < 2048:
                raise ValueError("Invalid verification key")
            return cls(issuer, audience, settings.iam_expected_kid, subjects, key)
        except (ValueError, TypeError, OSError, UnsupportedAlgorithm):
            # No key, path, decoded claims or token is ever in error metadata.
            raise AuthError("AI_AUTH_CONFIGURATION_INVALID", 503) from None

    def verify(self, token: str) -> str:
        if self.key is None:
            raise AuthError("AI_AUTH_CONFIGURATION_INVALID", 503)
        try:
            if not token or len(token) > 8192:
                raise ValueError("Invalid token size")
            header = jwt.get_unverified_header(token)
            if header.get("alg") != "RS256" or header.get("kid") != self.kid or header.get("typ") != "JWT" or header.get("crit"):
                raise ValueError("Unsupported header")
            claims = jwt.decode(token, self.key, algorithms=["RS256"], issuer=self.issuer, audience=self.audience,
                leeway=15, options={"require":["iss","aud","sub","service","iat","nbf","exp","jti"], "strict_aud":True})
            # Same service identity/lifetime pattern as Billing's existing
            # verifier. IAM's current user JWT has account sub + sid/sst and
            # is categorically unsuitable, even if an account were allowlisted.
            if "sid" in claims or "sst" in claims:
                raise ValueError("Account token")
            if any(type(claims[name]) is not int for name in ("iat", "nbf", "exp")):
                raise ValueError("Invalid time claims")
            if claims["nbf"] != claims["iat"] or not 0 < claims["exp"] - claims["iat"] <= 300:
                raise ValueError("Invalid lifetime")
            from uuid import UUID
            if UUID(claims["jti"]).int == 0:
                raise ValueError("Invalid token identity")
            subject = claims["sub"]
            if not isinstance(subject, str) or re.fullmatch(r"[A-Za-z0-9._:-]{1,100}", subject) is None or claims["service"] != subject:
                raise ValueError("Invalid service identity")
        except (jwt.PyJWTError, ValueError, TypeError, AttributeError):
            raise AuthError("AI_AUTH_INVALID_TOKEN", 401) from None
        if subject not in self.subjects:
            raise AuthError("AI_AUTH_CALLER_FORBIDDEN", 403)
        return subject
