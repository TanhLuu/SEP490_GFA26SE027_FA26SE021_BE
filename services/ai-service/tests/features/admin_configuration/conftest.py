"""Handler unit tests isolate the shared catalog lookup; integration tests exercise the actual DB guards."""
from unittest.mock import AsyncMock
import pytest
from app.features.admin_configuration import service


@pytest.fixture(autouse=True)
def runtime_state(monkeypatch):
    selected = AsyncMock(return_value=False)
    monkeypatch.setattr(service, 'selected_in_runtime', selected)
    monkeypatch.setattr(service, 'pin_runtime_defaults', AsyncMock())
    monkeypatch.setattr(service, 'vector_used', AsyncMock(return_value=False))
    monkeypatch.setattr(service, 'delete_vectors', AsyncMock())
    return selected
