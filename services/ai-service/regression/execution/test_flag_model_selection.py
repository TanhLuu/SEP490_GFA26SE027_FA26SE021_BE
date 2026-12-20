"""A dedicated member-assessment model must not change assistant, matching or embeddings."""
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
    flag_provider = SimpleNamespace(code='flag-server', is_enabled=True)
    def model(code, kind='CHAT', provider=local):
        return SimpleNamespace(code=code, model_kind=kind, is_enabled=True), provider
    return [model('demo-chat'), model('bizconnect-flag-3b', provider=flag_provider),
            model('demo-embedding', 'EMBEDDING')]


def chosen(settings, feature, kind='CHAT'):
    with feature_scope(feature):
        return choose_model(catalog(), kind, settings, SHARED)[0].code


def test_without_flag_override_all_functions_keep_the_shared_model():
    settings = Settings(AI_ENVIRONMENT='Test')
    assert {chosen(settings, feature) for feature in (CHAT, MATCHING, ANALYSIS)} == {'demo-chat'}


def test_flag_can_use_another_provider_without_changing_other_functions():
    settings = Settings(AI_ENVIRONMENT='Test', AI_FLAG_CHAT_MODEL_CODE='bizconnect-flag-3b')
    assert chosen(settings, ANALYSIS) == 'bizconnect-flag-3b'
    assert chosen(settings, CHAT) == 'demo-chat'
    assert chosen(settings, MATCHING) == 'demo-chat'
    for feature in (CHAT, MATCHING, ANALYSIS):
        assert chosen(settings, feature, 'EMBEDDING') == 'demo-embedding'


def test_empty_override_uses_the_shared_model():
    settings = Settings(AI_ENVIRONMENT='Test', AI_FLAG_CHAT_MODEL_CODE='  ')
    assert settings.flag_chat_model_code is None
    assert chosen(settings, ANALYSIS) == 'demo-chat'


def test_invalid_flag_model_only_fails_member_assessment():
    settings = Settings(AI_ENVIRONMENT='Test', AI_FLAG_CHAT_MODEL_CODE='missing-model')
    with pytest.raises(ExecutionError):
        chosen(settings, ANALYSIS)
    assert chosen(settings, CHAT) == 'demo-chat'
    assert chosen(settings, MATCHING) == 'demo-chat'


@pytest.mark.parametrize('disabled', ['model', 'provider'])
def test_disabled_flag_model_is_not_replaced_by_the_shared_model(disabled):
    settings = Settings(AI_ENVIRONMENT='Test', AI_FLAG_CHAT_MODEL_CODE='bizconnect-flag-3b')
    rows = catalog()
    model, provider = rows[1]
    (model if disabled == 'model' else provider).is_enabled = False
    with feature_scope(ANALYSIS), pytest.raises(ExecutionError):
        choose_model(rows, 'CHAT', settings, SHARED)
