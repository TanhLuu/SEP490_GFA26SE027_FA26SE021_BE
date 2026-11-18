"""Current policy updates and cache invalidation do not depend on revision counters."""
from unittest.mock import AsyncMock, patch

import pytest

from app.core.config import Settings
from app.features.entitlement.usage_policy import UsagePolicyService, apply_configuration, effective_settings, server_limits
from app.features.entitlement.usage_policy_schemas import DEFAULT_USAGE_CONFIGURATION, UsageConfiguration, UsagePolicyChange
from tests.test_report5_units import FakeSession, database, usage


@pytest.mark.asyncio
async def test_first_save_and_retry_keep_one_current_row():
    session = FakeSession()
    service = UsagePolicyService(database(session), Settings())
    change = UsagePolicyChange(configuration=usage())
    with patch('app.features.entitlement.usage_policy.validate_models', new=AsyncMock()):
        first = await service.change(change)
        session.get_value = session.added[0]
        retried = await service.change(change)
    assert first == retried
    assert len(session.added) == 1 and session.added[0].id == 1
    assert set(first) == {'configuration', 'server_limits', 'limit_rule', 'source'}


@pytest.mark.asyncio
async def test_content_change_changes_cache_identity_and_preserves_inflight_settings():
    from types import SimpleNamespace

    saved = SimpleNamespace(configuration=usage())
    session = FakeSession(get=saved)
    db = database(session)
    initial = await effective_settings(db, Settings())
    same = await effective_settings(db, Settings())
    assert same.usage_policy_fingerprint == initial.usage_policy_fingerprint
    saved.configuration = usage(answer_style='CONCISE')
    changed = await effective_settings(db, Settings())
    assert changed.usage_policy_fingerprint != initial.usage_policy_fingerprint
    assert changed.assistant_answer_style == 'CONCISE'
    assert await effective_settings(db, initial) is initial
    assert initial.assistant_answer_style == 'STANDARD'


def test_fingerprint_uses_normalized_content_including_cache_settings():
    initial = apply_configuration(Settings(), DEFAULT_USAGE_CONFIGURATION)
    reordered = DEFAULT_USAGE_CONFIGURATION.model_validate(dict(reversed(list(DEFAULT_USAGE_CONFIGURATION.model_dump().items()))))
    assert apply_configuration(Settings(), reordered).usage_policy_fingerprint == initial.usage_policy_fingerprint
    changed = DEFAULT_USAGE_CONFIGURATION.model_copy(update={'cache_seconds': 60})
    assert apply_configuration(Settings(), changed).usage_policy_fingerprint != initial.usage_policy_fingerprint


def test_server_limits_expose_active_budgets_without_retired_social_generation():
    limits = server_limits(Settings())
    assert set(limits) == {
        'chat_output_tokens', 'summary_output_tokens', 'matching_output_tokens',
        'engagement_output_tokens', 'planning_output_tokens', 'clarification_output_tokens',
        'context_max_chars', 'history_max_chars',
        'document_read_max_calls', 'document_read_max_chunks', 'document_read_output_tokens',
        'document_read_max_citations', 'document_workflow_timeout_seconds',
    }


def test_existing_policy_ignores_retired_budget_without_changing_admin_choices():
    existing = DEFAULT_USAGE_CONFIGURATION.model_dump() | {'dialogue_output_tokens': 999999}
    restored = UsageConfiguration.model_validate(existing)
    assert restored.model_dump() == DEFAULT_USAGE_CONFIGURATION.model_dump()
    runtime = apply_configuration(Settings(), restored)
    assert 'dialogue_output_tokens' not in server_limits(runtime)
