from uuid import uuid4

from sqlalchemy.exc import OperationalError

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.admin_configuration import handlers
from app.features.admin_configuration.queries import ListModelsQuery
from app.models import AiModel
from tests.common.data import NOW
from tests.common.fakes import FakeSession, database


def model(code):
    return AiModel(id=uuid4(), provider_id=uuid4(), code=code, display_name=code, provider_model_name=code, model_kind="CHAT",
                   context_window=8192, max_output_tokens=1024, is_enabled=True, created_at=NOW, updated_at=NOW)


class TestListModelsQueryHandler:
    async def test_lists_model_metadata(self):
        session = FakeSession(models=[model("qwen")])

        rows = await handlers.ListModelsQueryHandler(database(session), Settings()).handle(ListModelsQuery())

        assert [(row["code"], row["model_kind"], row["context_window"]) for row in rows] == [("qwen", "CHAT", 8192)]

    async def test_database_failure_is_persistence_unavailable(self):
        class Broken(FakeSession):
            async def scalars(self, *_):
                raise OperationalError("select", {}, Exception("down"))

        with pytest.raises(ExecutionError) as error:
            await handlers.ListModelsQueryHandler(database(Broken()), Settings()).handle(ListModelsQuery())
        assert error.value.code == ErrorCode.PERSISTENCE_UNAVAILABLE

    async def test_empty_models_table_returns_empty_list(self):
        rows = await handlers.ListModelsQueryHandler(database(FakeSession(models=[])), Settings()).handle(ListModelsQuery())

        assert rows == []
