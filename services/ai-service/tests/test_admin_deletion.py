from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest
from sqlalchemy.exc import IntegrityError

from app.api.dependencies.service_auth import BoundaryError
from app.services.admin_configuration import AdminConfiguration


class Transaction:
    def __init__(self, session):
        self.session = session

    async def __aenter__(self):
        return self.session

    async def __aexit__(self, *_):
        return False


def configuration(results):
    session = SimpleNamespace(scalar=AsyncMock(side_effect=results), delete=AsyncMock(), flush=AsyncMock())
    database = SimpleNamespace(sessions=SimpleNamespace(begin=lambda: Transaction(session)))
    return AdminConfiguration(database, None), session


@pytest.mark.parametrize("kind", ["provider", "model"])
async def test_unused_resource_deletes_without_cascade(kind):
    provider, model = SimpleNamespace(id=uuid4()), SimpleNamespace(id=uuid4())
    service, session = configuration([provider, False, False, False] if kind == "provider" else [provider, model, False, False])
    result = await (service.delete_provider("local") if kind == "provider" else service.delete_model("local", "chat"))
    assert result == {"deleted": True}
    session.delete.assert_awaited_once_with(provider if kind == "provider" else model)


@pytest.mark.parametrize("results,model_code,code", [
    ([None], None, "AI_ADMIN_PROVIDER_NOT_FOUND"),
    ([SimpleNamespace(id=uuid4()), True], None, "AI_ADMIN_PROVIDER_HAS_MODELS"),
    ([SimpleNamespace(id=uuid4()), None], "chat", "AI_ADMIN_MODEL_NOT_FOUND"),
    ([SimpleNamespace(id=uuid4()), SimpleNamespace(id=uuid4()), True], "chat", "AI_ADMIN_RESOURCE_IN_USE"),
    ([SimpleNamespace(id=uuid4()), SimpleNamespace(id=uuid4()), False, True], "chat", "AI_ADMIN_PACKAGE_REFERENCE"),
])
async def test_references_and_missing_resources_do_not_delete(results, model_code, code):
    service, session = configuration(results)
    with pytest.raises(BoundaryError) as failure:
        await (service.delete_model("local", model_code) if model_code else service.delete_provider("local"))
    assert failure.value.code == code
    session.delete.assert_not_awaited()


async def test_concurrent_foreign_key_reference_returns_conflict():
    service, session = configuration([SimpleNamespace(id=uuid4()), False, False, False])
    session.flush.side_effect = IntegrityError("", {}, Exception())
    with pytest.raises(BoundaryError) as failure:
        await service.delete_provider("local")
    assert failure.value.code == "AI_ADMIN_RESOURCE_IN_USE"
    assert failure.value.status == 409
