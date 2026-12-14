from unittest.mock import AsyncMock

import pytest
from asyncpg import TooManyConnectionsError

from app.features.assistant.service import GroundedAssistantService

pytestmark = pytest.mark.integration


async def test_database_saturation_is_a_safe_temporary_failure(ai_host, monkeypatch):
    tenant = await ai_host.tenant()
    monkeypatch.setattr(GroundedAssistantService, '_answer', AsyncMock(
        side_effect=TooManyConnectionsError('private database diagnostics')))
    response = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant), json={
        'tenant_id': str(tenant), 'user_message': 'Hội phí bao nhiêu?', 'retrieval_query': 'Hội phí bao nhiêu?',
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': []})
    assert response.status_code == 503
    assert response.json()['code'] == 'AI_PERSISTENCE_UNAVAILABLE'
    assert 'private' not in response.text
