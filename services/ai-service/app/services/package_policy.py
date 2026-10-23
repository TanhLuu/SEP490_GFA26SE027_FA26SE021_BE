"""Signed usage limits purchased with the current SaaS package."""
from pydantic import ValidationError
from app.schemas.entitlement import PackageUsageLimits
from app.services.errors import ErrorCode, ExecutionError


def usage_limits(projection):
    try:
        return PackageUsageLimits.model_validate(projection.ai_usage_limits)
    except (AttributeError, ValidationError):
        raise ExecutionError(ErrorCode.USAGE_LIMIT_NOT_CONFIGURED) from None
