"""Signed usage limits purchased with the current SaaS package."""
from pydantic import ValidationError
from app.features.entitlement.schemas import PackageUsageLimits
from app.core.errors import ErrorCode, ExecutionError


def usage_limits(projection):
    try:
        return PackageUsageLimits.model_validate(projection.ai_usage_limits)
    except (AttributeError, ValidationError):
        raise ExecutionError(ErrorCode.USAGE_LIMIT_NOT_CONFIGURED) from None
