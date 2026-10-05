from contextlib import asynccontextmanager

from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse

from app import __version__
from app.api.routes import health, system
from app.core.config import Settings
from app.core.logging import configure_logging
from app.db.seed import seed_development
from app.db.session import Database


def create_app(settings: Settings | None = None) -> FastAPI:
    settings = settings or Settings()
    logger = configure_logging(settings.environment, settings.log_level)

    @asynccontextmanager
    async def lifespan(application: FastAPI):
        database = Database(settings.connection_string.get_secret_value() if settings.connection_string else None)
        application.state.database = database
        try:
            try:
                await seed_development(settings, database)
            except Exception:
                # An optional development seed outage must not prevent liveness.
                logger.warning("development_seed_failed")
            logger.info("service_started")
            yield
        finally:
            await database.close()
            logger.info("service_stopped")

    docs_enabled = settings.environment in {"Development", "Test"}
    application = FastAPI(
        title="BizConnect AI Service", version=__version__, lifespan=lifespan,
        docs_url="/swagger" if docs_enabled else None,
        openapi_url="/swagger/v1/swagger.json" if docs_enabled else None,
        redoc_url=None,
    )
    application.state.settings = settings
    application.include_router(health.router)
    application.include_router(system.router)

    @application.exception_handler(Exception)
    async def unexpected_error(request: Request, exception: Exception) -> JSONResponse:
        logger.error("unhandled_request_error")
        return JSONResponse({"status": "error", "code": "INTERNAL_ERROR"}, status_code=500)

    return application
