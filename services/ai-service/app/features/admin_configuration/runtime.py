"""The shared model pair, editable only through authenticated administration."""
import hashlib
import json

from sqlalchemy import select, text

from app.core.errors import BoundaryError, ExecutionError
from app.models import AiModel, AiProvider
from app.models.runtime import AiRuntimeModels
from app.providers.model_selector import choose_model, runtime_models, validate_base_url

CONFIGURATION_LOCK = 419520261020


async def catalog(session):
    return (await session.execute(select(AiModel, AiProvider).join(AiProvider, AiModel.provider_id == AiProvider.id)
        .order_by(AiProvider.code, AiModel.code))).all()


def version_for(rows, settings, references):
    payload = dict(references=references, defaults=[getattr(settings, name, None) for name in (
        'runtime_chat_provider', 'runtime_chat_model', 'runtime_embedding_provider', 'runtime_embedding_model')],
        catalog=[(str(m.id), str(m.updated_at), str(p.id), str(p.updated_at)) for m, p in rows])
    return hashlib.sha256(json.dumps(payload, sort_keys=True, default=str).encode()).hexdigest()


def status_for(rows, settings, references):
    try:
        default_url = validate_base_url(settings.local_ollama_url)
        if not default_url.endswith('/v1'):
            default_url += '/v1'
    except ExecutionError:
        default_url = None
    result = dict(configured=True, configuration_source='ADMIN_CONFIGURATION' if references else 'DEPLOYMENT',
        code='AI_RUNTIME_CONFIGURED', version=version_for(rows, settings, references), chat=None, embedding=None,
        default_provider_base_url=default_url)
    for field, kind in (('chat', 'CHAT'), ('embedding', 'EMBEDDING')):
        try:
            model, provider = choose_model(rows, kind, settings, references)
            validate_base_url(provider.base_url)
            result[field] = dict(provider_code=provider.code, model_code=model.code, display_name=model.display_name)
        except ExecutionError as error:
            result.update(configured=False, code=error.code.value)
    return result


async def runtime_status(database, settings):
    async with database.sessions() as session:
        return status_for(await catalog(session), settings, await runtime_models(session))


async def change_runtime(database, settings, body):
    from app.features.admin_configuration.provider_connection import ProviderConnectionTester
    from app.features.admin_configuration.service import metadata
    references = dict(chat=body.chat.model_dump(), embedding=body.embedding.model_dump())
    async with database.sessions() as session:
        rows = await catalog(session)
        current = status_for(rows, settings, await runtime_models(session))
    if current['version'] != body.expected_version:
        raise BoundaryError('AI_ADMIN_CONFIGURATION_CONFLICT', 409)
    try:
        desired = [(kind, *choose_model(rows, kind, settings, references)) for kind in ('CHAT', 'EMBEDDING')]
    except ExecutionError:
        raise BoundaryError('AI_RUNTIME_MODEL_INVALID', 422) from None
    previous = current['embedding']
    embedding_changed = previous is not None and (previous['provider_code'], previous['model_code']) != (
        body.embedding.provider_code, body.embedding.model_code)
    if embedding_changed and not body.embedding_reindex_confirmed:
        raise BoundaryError('AI_EMBEDDING_REINDEX_CONFIRMATION_REQUIRED', 409)
    # Network checks do not hold a DB transaction. The catalog fingerprint is checked again after the probes.
    for _, model, provider in desired:
        result = await ProviderConnectionTester(settings).test(metadata(provider), metadata(model))
        if not result['success'] or result.get('model_kind_supported') is False:
            raise BoundaryError('AI_RUNTIME_CONNECTION_FAILED', 422)
    async with database.sessions.begin() as session:
        await session.execute(text('SELECT pg_advisory_xact_lock(:key)'), {'key': CONFIGURATION_LOCK})
        rows = await catalog(session)
        if version_for(rows, settings, await runtime_models(session)) != body.expected_version:
            raise BoundaryError('AI_ADMIN_CONFIGURATION_CONFLICT', 409)
        selected = {kind: choose_model(rows, kind, settings, references)[0].id for kind in ('CHAT', 'EMBEDDING')}
        row = await session.get(AiRuntimeModels, 1)
        if row is None:
            session.add(AiRuntimeModels(id=1, chat_model_id=selected['CHAT'], embedding_model_id=selected['EMBEDDING']))
        else:
            row.chat_model_id, row.embedding_model_id = selected['CHAT'], selected['EMBEDDING']
        await session.flush()
        return status_for(rows, settings, references)


async def selected_in_runtime(session, settings, provider_code, model_code=None):
    rows = await catalog(session)
    references = await runtime_models(session)
    if isinstance(references, dict):
        for reference in references.values():
            if isinstance(reference, dict) and reference.get('provider_code') == provider_code and (
                    model_code is None or reference.get('model_code') == model_code):
                return True
    for kind in ('CHAT', 'EMBEDDING'):
        try:
            model, provider = choose_model(rows, kind, settings, references)
        except ExecutionError:
            continue
        if provider.code == provider_code and (model_code is None or model.code == model_code):
            return True
    return False


async def pin_runtime_defaults(session, settings):
    """Adding an enabled catalog entry must not make a formerly unambiguous running pair ambiguous."""
    if await runtime_models(session) is not None:
        return
    current = status_for(await catalog(session), settings, None)
    if not current['configured']:
        return
    rows = await catalog(session)
    chat = choose_model(rows, 'CHAT', settings)[0]
    embedding = choose_model(rows, 'EMBEDDING', settings)[0]
    session.add(AiRuntimeModels(id=1, chat_model_id=chat.id, embedding_model_id=embedding.id))
    await session.flush()
