import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import handlers, trained_model
from app.features.engagement.queries import GetEngagementModelQuery


@pytest.fixture(autouse=True)
def fresh_model():
    trained_model.current.cache_clear()
    yield
    trained_model.current.cache_clear()


def read():
    return handlers.GetEngagementModelQueryHandler().handle(GetEngagementModelQuery())


class TestGetEngagementModelQueryHandler:
    async def test_shipped_model_is_described_without_its_coefficients(self):
        view = await read()

        assert view.source == "SYNTHETIC" and view.synthetic
        assert view.parameters["input_rows"] == 10_000 and view.training_rows <= 10_000
        assert any(point["threshold"] == view.threshold for point in trained_model.current().threshold_curve)
        assert not {"model_artifact", "threshold_curve"} & view.model_dump().keys()

    @pytest.mark.parametrize("content", [None, "", "{}"])
    async def test_missing_or_damaged_file_is_unavailable(self, monkeypatch, tmp_path, content):
        path = tmp_path / "model.json"
        if content is not None:
            path.write_text(content)
        monkeypatch.setattr(trained_model, "MODEL_FILE", path)

        with pytest.raises(ExecutionError) as error:
            await read()
        assert error.value.code == ErrorCode.ENGAGEMENT_MODEL_UNAVAILABLE
