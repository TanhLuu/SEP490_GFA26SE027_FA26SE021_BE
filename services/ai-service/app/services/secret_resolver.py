import os
import re
from typing import Protocol

from pydantic import SecretStr

from app.services.errors import ErrorCode, ExecutionError


class SecretResolver(Protocol):
    def resolve(self, reference: str | None) -> SecretStr | None: ...


class EnvironmentSecretResolver:
    def resolve(self, reference: str | None) -> SecretStr | None:
        if reference is None:
            return None
        match = re.fullmatch(r"env://([A-Za-z_][A-Za-z0-9_]{0,248})", reference)
        if match is None:
            # secret:// remains deliberately unsupported; no fabricated store adapter.
            raise ExecutionError(ErrorCode.SECRET_UNAVAILABLE)
        value = os.environ.get(match.group(1))
        if not value or not value.strip() or len(value) > 4096 or any(ord(char) < 32 or ord(char) == 127 for char in value):
            raise ExecutionError(ErrorCode.SECRET_UNAVAILABLE)
        # No cache: a replacement environment value affects the next operation.
        return SecretStr(value)
