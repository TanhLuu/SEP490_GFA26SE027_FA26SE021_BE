"""AI consumer trust contract. Never treat an IAM account JWT as a service JWT."""
import re
import json
from dataclasses import dataclass, field
from types import MappingProxyType
from typing import Mapping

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
    subjects: frozenset[str]
    keys: Mapping[str, RSAPublicKey] = field(repr=False)

    @classmethod
    def from_settings(cls, settings: Settings):
        try:
            production = settings.environment == "Production"
            issuer = settings.iam_issuer if production else settings.iam_issuer or "https://localhost:5100"
            audience = settings.iam_audience if production else settings.iam_audience or "bizconnect.local"
            subjects = frozenset(s.strip() for s in settings.allowed_service_subjects.split(",") if s.strip())
            supplied = settings.iam_trusted_keys_json is not None or any((settings.iam_expected_kid, settings.iam_public_key_path, settings.allowed_service_subjects))
            if not supplied and not production:
                return cls(issuer, audience, frozenset(), MappingProxyType({}))
            if not issuer or not issuer.strip() or not audience or not audience.strip() or not subjects:
                raise ValueError("Incomplete trust")
            if any(re.fullmatch(r"[A-Za-z0-9._:-]{1,100}", s) is None for s in subjects):
                raise ValueError("Invalid allowlist")
            # Explicit ring wins completely; never merge contradictory legacy settings.
            entries = json.loads(settings.iam_trusted_keys_json) if settings.iam_trusted_keys_json is not None else [
                {"kid":settings.iam_expected_kid, "public_key_path":settings.iam_public_key_path}]
            if not isinstance(entries, list) or not 1 <= len(entries) <= 16:
                raise ValueError("Invalid key ring")
            keys = {}
            for entry in entries:
                if not isinstance(entry, dict) or set(entry) != {"kid", "public_key_path"}:
                    raise ValueError("Invalid key entry")
                kid, path = entry["kid"], entry["public_key_path"]
                if not isinstance(kid, str) or re.fullmatch(r"[A-Za-z0-9._:-]{1,128}", kid) is None or kid in keys:
                    raise ValueError("Invalid key identity")
                if not isinstance(path, str) or not path.strip() or len(path) > 4096:
                    raise ValueError("Invalid key path")
                with open(path, "rb") as stream:
                    material = stream.read(16385)
                if len(material) > 16384 or b"PRIVATE KEY" in material:
                    raise ValueError("Invalid public material")
                key = load_pem_public_key(material)
                if not isinstance(key, RSAPublicKey) or key.key_size < 2048:
                    raise ValueError("Invalid verification key")
                keys[kid] = key
            return cls(issuer, audience, subjects, MappingProxyType(keys))
        except (ValueError, TypeError, OSError, UnsupportedAlgorithm):
            # No key, path, decoded claims or token is ever in error metadata.
            raise AuthError("AI_AUTH_CONFIGURATION_INVALID", 503) from None

    def verify(self, token: str) -> str:
        if not self.keys:
            raise AuthError("AI_AUTH_CONFIGURATION_INVALID", 503)
        try:
            if not token or len(token) > 8192:
                raise ValueError("Invalid token size")
            header = jwt.get_unverified_header(token)
            kid = header.get("kid")
            if header.get("alg") != "RS256" or not isinstance(kid, str) or kid not in self.keys or header.get("typ") != "JWT" or header.get("crit"):
                raise ValueError("Unsupported header")
            claims = jwt.decode(token, self.keys[kid], algorithms=["RS256"], issuer=self.issuer, audience=self.audience,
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
