import httpx
from sqlalchemy.engine import make_url

from usage_policy_helpers import PolicySettings as Settings
from app.db.session import Database
from app.main import create_app
from conftest import test_database_url as database_url


async def test_readiness_workflow():
    url = database_url("readiness")
    application = create_app(Settings(AI_ENVIRONMENT="Test", ConnectionStrings__DefaultConnection=url))
    async with application.router.lifespan_context(application):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=application), base_url="http://test") as client:
            assert (await client.get("/health")).status_code == 200
            assert (await client.get("/health/ready")).status_code == 200
            # A real failed PostgreSQL connection, not a mocked readiness response.
            available = application.state.database
            unavailable = Database(make_url(url).set(host="127.0.0.1", port=1).render_as_string(hide_password=False))
            application.state.database = unavailable
            try:
                assert (await client.get("/health")).status_code == 200
                failed = await client.get("/health/ready")
                assert failed.status_code == 503
                assert failed.json() == {"status": "not_ready", "service": "ai-service"}
            finally:
                application.state.database = available
                await unavailable.close()
            assert (await client.get("/health/ready")).status_code == 200
