import pytest


@pytest.fixture
def stub_service(monkeypatch):
    """Makes a handler build a recording stub instead of its real service.

    stub = stub_service(handlers, "RecommendationService", "recommend", result=...)
    """
    from tests.common.fakes import service_returning

    def replace(module, name, method, result=None, error=None):
        stub, (target, attribute, factory) = service_returning(module, name, method, result, error)
        monkeypatch.setattr(target, attribute, factory)
        return stub
    return replace
