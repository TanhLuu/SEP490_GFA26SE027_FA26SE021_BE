"""Trusted operation scope for shared retrieval/embedding calls; isolated per async task."""
from contextlib import contextmanager
from contextvars import ContextVar
from functools import wraps

CHAT = 'AI_ACCESS'
MATCHING = 'B2B_NETWORKING'
ANALYSIS = 'ADVANCED_ANALYTICS'
FEATURES = (CHAT, MATCHING, ANALYSIS)
_feature = ContextVar('ai_operation_feature', default=CHAT)


def current_feature():
    return _feature.get()


def execution_feature(capability):
    if capability.startswith(('matching.', 'recommendation.')):
        return MATCHING
    if capability.startswith('engagement.'):
        return ANALYSIS
    if capability.startswith('assistant.'):
        return CHAT
    return current_feature()  # Shared embedding inherits its trusted caller, never a user-supplied scope.


@contextmanager
def feature_scope(feature):
    if feature not in FEATURES:
        raise ValueError('Unsupported AI operation feature')
    token = _feature.set(feature)
    try:
        yield
    finally:
        _feature.reset(token)


def scoped_feature(feature):
    def decorate(operation):
        @wraps(operation)
        async def guarded(*args, **kwargs):
            with feature_scope(feature):
                return await operation(*args, **kwargs)
        return guarded
    return decorate


def scoped_execution(operation):
    @wraps(operation)
    async def guarded(self, request, *args, **kwargs):
        with feature_scope(execution_feature(request.capability)):
            return await operation(self, request, *args, **kwargs)
    return guarded
