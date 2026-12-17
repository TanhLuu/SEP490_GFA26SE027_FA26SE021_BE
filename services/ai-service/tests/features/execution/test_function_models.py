"""Each AI function (assistant, matching, Flag) may run its own chat model; embeddings stay shared."""
from types import SimpleNamespace

import pytest

from app.core.config import Settings
from app.core.errors import ExecutionError
from app.features.execution.feature_scope import ANALYSIS, CHAT, MATCHING, feature_scope
from app.providers.model_selector import choose_model

SHARED = {'chat': {'provider_code': 'local', 'model_code': 'demo-chat'},
          'embedding': {'provider_code': 'local', 'model_code': 'demo-embedding'}}


def catalog():
    local = SimpleNamespace(code='local', is_enabled=True)
    def model(code, kind='CHAT'):
        return SimpleNamespace(code=code, model_kind=kind, is_enabled=True), local
    return [model('demo-chat'), model('bizconnect-flag-3b'), model('demo-embedding', 'EMBEDDING')]


def chosen(settings, feature, kind='CHAT'):
    with feature_scope(feature):
        return choose_model(catalog(), kind, settings, SHARED)[0].code


def test_without_dedicated_models_every_function_uses_the_shared_chat_model():
    settings = Settings(AI_ENVIRONMENT='Test')
    assert {chosen(settings, feature) for feature in (CHAT, MATCHING, ANALYSIS)} == {'demo-chat'}


def test_flag_uses_its_own_model_and_other_functions_keep_the_shared_one():
    settings = Settings(AI_ENVIRONMENT='Test', AI_FLAG_CHAT_MODEL_CODE='bizconnect-flag-3b')
    assert chosen(settings, ANALYSIS) == 'bizconnect-flag-3b'
    assert chosen(settings, CHAT) == 'demo-chat'
    assert chosen(settings, MATCHING) == 'demo-chat'
    # Embeddings are shared by every function: changing them would require reindexing.
    assert chosen(settings, ANALYSIS, 'EMBEDDING') == 'demo-embedding'


def test_empty_setting_means_shared_model():
    settings = Settings(AI_ENVIRONMENT='Test', AI_FLAG_CHAT_MODEL_CODE='  ')
    assert settings.flag_chat_model_code is None
    assert chosen(settings, ANALYSIS) == 'demo-chat'


def test_unknown_dedicated_model_is_reported_not_silently_replaced():
    settings = Settings(AI_ENVIRONMENT='Test', AI_MATCHING_CHAT_MODEL_CODE='missing-model')
    with pytest.raises(ExecutionError):
        chosen(settings, MATCHING)
