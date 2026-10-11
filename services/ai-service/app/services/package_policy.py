"""Signed, purchased package policy. Legacy tenant configuration is never consulted."""
from app.schemas.entitlement import PackageTokenPolicy
from app.services.errors import ErrorCode, ExecutionError


def token_policy(projection):
    value = getattr(projection, "ai_token_policy", None)
    if value is None or getattr(projection, "ai_models", None) is None:
        raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
    return PackageTokenPolicy.model_validate(value)


async def current_policy(session, tenant):
    # Local import avoids entitlement -> token_budget -> policy import cycles.
    from app.services.entitlement import require_entitlement
    return token_policy(await require_entitlement(session, tenant))
