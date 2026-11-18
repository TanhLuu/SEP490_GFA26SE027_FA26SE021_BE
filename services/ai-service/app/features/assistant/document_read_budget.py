"""Bound evidence before provider fitting; reserve question, instructions and output.

UTF-8 byte length is a conservative token upper bound for byte-level models such
as the local Qwen model. It deliberately overestimates Vietnamese input. No claim
of an exact provider-token count is made.
"""
from app.core.errors import ErrorCode, ExecutionError
from app.features.entitlement.service import require_entitlement


def input_cost(messages):
    return 512 + sum(len(m.content.encode('utf-8')) + 16 for m in messages)


async def context_window(execution, command, settings):
    async with execution.database.sessions() as session:
        entitlement = await require_entitlement(session, command.tenant_id)
    excluded, windows = set(), []
    for _ in range(settings.usage_max_failovers + 1):
        try:
            model = await execution.selector.select(command, ai_models=entitlement.ai_models, excluded=excluded)
        except ExecutionError as error:
            if error.code == ErrorCode.MODEL_NOT_CONFIGURED and windows:
                break
            raise
        if not model.context_window or model.context_window < 2048:
            raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)
        windows.append(model.context_window)
        excluded.add((model.provider_code, model.model_code))
    return min(windows)


def fits(messages, window, output_tokens):
    return input_cost(messages) + output_tokens <= window
