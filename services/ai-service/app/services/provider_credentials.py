"""Administrator-entered provider API keys, sealed with AES-256-GCM.

The ciphertext is bound to its provider row and key version, so copying it to
another provider or relabelling its version fails authentication. Plaintext is
resolved per provider call and never cached, logged, or returned by any API."""
import base64
import binascii
import json
import os
import re
from uuid import UUID

from cryptography.exceptions import InvalidTag
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from pydantic import SecretStr

from app.core.config import Settings
from app.services.errors import ErrorCode, ExecutionError

ENVELOPE_VERSION = 1
NONCE_BYTES = 12
MAX_API_KEY_CHARS = 4096
_VERSION = re.compile(r"^[A-Za-z0-9_-]{1,50}$")


class CredentialEncryptionUnavailable(Exception):
    """The deployment has not supplied usable envelope keys."""


class ProviderCredentials:
    def __init__(self, settings: Settings):
        self.settings = settings

    def _keys(self) -> dict[str, bytes]:
        raw = self.settings.credential_keys_json
        if raw is None:
            raise CredentialEncryptionUnavailable()
        try:
            document = json.loads(raw.get_secret_value())
            if not isinstance(document, dict) or not document:
                raise ValueError
            keys = {}
            for version, encoded in document.items():
                if not isinstance(version, str) or not _VERSION.fullmatch(version) or not isinstance(encoded, str):
                    raise ValueError
                key = base64.b64decode(encoded, validate=True)
                if len(key) != 32:
                    raise ValueError
                keys[version] = key
            return keys
        except (ValueError, TypeError, binascii.Error):
            raise CredentialEncryptionUnavailable() from None

    def _current(self) -> tuple[str, bytes]:
        version = self.settings.credential_current_key_version
        if version is None or not _VERSION.fullmatch(version):
            raise CredentialEncryptionUnavailable()
        key = self._keys().get(version)
        if key is None:
            raise CredentialEncryptionUnavailable()
        return version, key

    @staticmethod
    def _associated(provider_id: UUID, version: str) -> bytes:
        return f"AI.ProviderCredential|{provider_id}|{version}".encode()

    def protect(self, provider_id: UUID, plaintext: str) -> tuple[bytes, str]:
        version, key = self._current()
        nonce = os.urandom(NONCE_BYTES)
        sealed = AESGCM(key).encrypt(nonce, plaintext.encode("utf-8"), self._associated(provider_id, version))
        return bytes([ENVELOPE_VERSION]) + nonce + sealed, version

    def unprotect(self, provider_id: UUID, ciphertext: bytes | None, version: str | None) -> SecretStr | None:
        """Return the provider key, None when none is stored; never the reason it failed."""
        if ciphertext is None and version is None:
            return None
        try:
            if ciphertext is None or version is None or len(ciphertext) <= 1 + NONCE_BYTES + 16 or ciphertext[0] != ENVELOPE_VERSION:
                raise ValueError
            key = self._keys().get(version)
            if key is None:
                raise ValueError
            plain = AESGCM(key).decrypt(ciphertext[1:1 + NONCE_BYTES], ciphertext[1 + NONCE_BYTES:],
                                        self._associated(provider_id, version))
            value = plain.decode("utf-8")
        except (ValueError, InvalidTag, UnicodeError, CredentialEncryptionUnavailable):
            raise ExecutionError(ErrorCode.SECRET_UNAVAILABLE) from None
        if not value.strip():
            raise ExecutionError(ErrorCode.SECRET_UNAVAILABLE)
        return SecretStr(value)

    def resolve(self, selection) -> SecretStr | None:
        """Resolve the key carried (sealed) by a SelectedModel."""
        return self.unprotect(selection.provider_id, selection.credential_ciphertext, selection.credential_key_version)
