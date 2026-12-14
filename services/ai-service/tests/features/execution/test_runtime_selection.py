from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.schemas import ExecutionRequest, Message
from app.providers.model_selector import ModelSelector, embedding_identity
from app.features.execution.runtime_settings import pin_settings


def model(code='chat', kind='CHAT'):
    return SimpleNamespace(id=uuid4(), code=code, model_kind=kind, provider_model_name=code,
                           is_enabled=True, max_output_tokens=1024, context_window=8192)


def provider():
    return SimpleNamespace(id=uuid4(), code='runtime', base_url='http://localhost:11434/v1',
                           is_enabled=True, max_concurrency=2)


class Repository:
    def __init__(self, rows):
        self.rows = rows

    async def configured_models(self, kind):
        return [(m, p) for m, p in self.rows if m.model_kind == kind]


def request(capability='assistant.grounded'):
    return ExecutionRequest(tenant_id=uuid4(), capability=capability, correlation_id='test',
                            messages=(Message(role='user', content='question'),))


async def test_every_association_uses_the_shared_model():
    chat, server = model(), provider()
    selected = await ModelSelector(Repository([(chat, server)]), Settings()).select(request())
    assert (selected.model_id, selected.provider_id, selected.server_slots) == (chat.id, server.id, 2)


async def test_ambiguous_catalog_is_rejected_instead_of_silently_changing_model():
    selector = ModelSelector(Repository([(model('first'), provider()), (model('second'), provider())]), Settings())
    with pytest.raises(ExecutionError) as error:
        await selector.select(request())
    assert error.value.code == ErrorCode.MODEL_NOT_CONFIGURED


async def test_deployment_can_select_an_existing_model_without_changing_its_identity():
    first, second, server = model('first'), model('second'), provider()
    settings = Settings().model_copy(update={'runtime_chat_provider': 'runtime', 'runtime_chat_model': 'second'})
    selected = await ModelSelector(Repository([(first, server), (second, server)]), settings).select(request())
    assert selected.model_id == second.id


async def test_embedding_uses_its_own_model_and_capacity_does_not_change_vector_identity():
    chat, embed, server = model(), model('embed', 'EMBEDDING'), provider()
    selector = ModelSelector(Repository([(chat, server), (embed, server)]), Settings())
    selected = await selector.select(request('embedding.generate'))
    server.max_concurrency = 4
    changed = await selector.select(request('embedding.generate'))
    assert selected.model_id == changed.model_id == embed.id
    assert embedding_identity(selected) == embedding_identity(changed)


def test_server_settings_bound_questions_cache_and_conversation_context():
    settings = pin_settings(Settings())
    assert settings.assistant_max_input_chars == 2000
    assert settings.assistant_cache_seconds == 86400
    assert settings.matching_requests_per_company_minute == 10
    assert settings.conversation_history_max_messages == 6
    assert settings.assistant_history_max_chars == settings.conversation_history_max_chars == 2000
    assert pin_settings(settings) is settings


async def test_sa_selection_overrides_deployment_without_changing_purchased_rights():
    first, second, server = model('first'), model('second'), provider()
    repository = Repository([(first, server), (second, server)])
    async def saved():
        return {'chat': {'provider_code': 'runtime', 'model_code': 'second'},
                'embedding': {'provider_code': 'runtime', 'model_code': 'embed'}}
    repository.runtime_models = saved
    settings = Settings().model_copy(update={'runtime_chat_provider': 'runtime', 'runtime_chat_model': 'first'})
    selected = await ModelSelector(repository, settings).select(request())
    assert selected.model_id == second.id


@pytest.mark.parametrize('url', ['http://user:secret@localhost:11434', 'http://localhost:11434?token=secret'])
def test_runtime_metadata_never_exposes_credentials_from_an_invalid_default_url(url):
    from app.features.admin_configuration.runtime import status_for
    settings = Settings().model_copy(update={'local_ollama_url': url})
    result = status_for([], settings, None)
    assert result['default_provider_base_url'] is None
    assert 'secret' not in str(result)
