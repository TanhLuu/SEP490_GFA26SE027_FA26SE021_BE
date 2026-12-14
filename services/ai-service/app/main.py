from contextlib import asynccontextmanager
import asyncio
from asyncpg import PostgresError
import anyio

from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse
from fastapi.exceptions import RequestValidationError

from app import __version__
from app.api.routes import health, integration, admin, tenant_storage
from app.auth.service_jwt import AuthError, ServiceJwtVerifier
from app.core.errors import BoundaryError
from app.api.dependencies.service_auth import bearer, require_service_call
from app.api.errors import safe_error, domain_status
from app.core.errors import ExecutionError
from app.core.config import Settings
from app.core.logging import configure_logging
from app.db.session import Database
from app.db.startup import initialize_database
from app.db import tenancy
from app.db.tenancy import each_scope
from app.api.tenant_scope import request_tenant
from app.api.middleware import InternalBodyLimitMiddleware
from app.providers.capacity import ProviderCapacity
from app.features.execution.execution_recovery import ExecutionRecovery
from app.features.execution.maintenance import maintenance_loop
from app.features.knowledge.embedding_reconciliation import reconciliation_loop
from app.features.assistant.assistant_cache import answer_cache_expiry_loop
from app.documents.models import DocumentError
from app.core.cache.redis_cache import RedisCache
from app.providers.local_model_readiness import LocalModelReadiness
from app import observability


def create_app(settings: Settings | None = None) -> FastAPI:
    settings = settings or Settings()
    verifier = ServiceJwtVerifier.from_settings(settings)  # Production fails closed before startup.
    logger = configure_logging(settings.environment, settings.log_level)

    @asynccontextmanager
    async def lifespan(application: FastAPI):
        await initialize_database(settings)
        database = Database(settings.connection_string.get_secret_value() if settings.connection_string else None)
        application.state.database = database
        database.redis_cache = RedisCache(settings)
        database.provider_capacity = ProviderCapacity(database, settings)
        application.state.local_models = LocalModelReadiness(database, settings, logger)
        model_task = (asyncio.create_task(application.state.local_models.run(), name='local-model-warmup')
                      if settings.local_model_warmup_enabled else None)
        embedding_task = (asyncio.create_task(reconciliation_loop(database, settings, logger), name='embedding-reconciliation')
                          if settings.embedding_reconcile_enabled and database.sessions else None)
        application.state.maintenance_task = None
        cache_expiry_task = asyncio.create_task(answer_cache_expiry_loop(database)) if database.sessions else None
        try:
            try:
                # Once per association schema when isolated; one association failing does not stop the others.
                failed = lambda tenant: logger.warning("startup_recovery_failed tenant=%s", tenant)
                recovered = sum(await each_scope(database, ExecutionRecovery(database, settings).recover_stale, failed))
                logger.info("startup_recovery_completed recovered=%d", recovered)
            except Exception:
                logger.warning("startup_recovery_failed")
            if settings.maintenance_enabled:
                application.state.maintenance_task = asyncio.create_task(maintenance_loop(database, settings, logger), name="ai-maintenance")
            if settings.grpc_enabled and settings.environment != "Test":
                from app.grpc_server import create_grpc_server
                grpc_server = await create_grpc_server(database, settings, verifier)
                await grpc_server.start()
                application.state.grpc_server = grpc_server
                logger.info("grpc_server_started port=%d", settings.grpc_port)
            logger.info("service_started")
            yield
        finally:
            if embedding_task is not None:
                embedding_task.cancel()
                try:
                    await embedding_task
                except asyncio.CancelledError:
                    pass
            if model_task is not None:
                model_task.cancel()
                try:
                    await model_task
                except asyncio.CancelledError:
                    pass
            if cache_expiry_task is not None:
                cache_expiry_task.cancel()
                try:
                    await cache_expiry_task
                except asyncio.CancelledError:
                    pass
            grpc_server = getattr(application.state, "grpc_server", None)
            if grpc_server is not None:
                await grpc_server.stop(grace=5)
                logger.info("grpc_server_stopped")
            task = application.state.maintenance_task
            if task is not None:
                task.cancel()
                try:
                    await task
                except asyncio.CancelledError:
                    pass
            await database.redis_cache.close()
            await database.close()
            await asyncio.to_thread(observability.shutdown, application)
            logger.info("service_stopped")

    docs_enabled = settings.environment in {"Development", "Test"}
    application = FastAPI(
        title="BizConnect AI Service", version=__version__, lifespan=lifespan,
        docs_url="/swagger" if docs_enabled else None,
        openapi_url="/swagger/v1/swagger.json" if docs_enabled else None,
        redoc_url=None,
    )
    application.state.settings = settings
    observability.configure(application)
    application.state.service_verifier = verifier
    application.state.document_extraction_limiter = anyio.CapacityLimiter(2)
    application.include_router(health.router)
    application.include_router(integration.router)
    application.include_router(admin.router)
    application.include_router(tenant_storage.router)

    @application.middleware("http")
    async def internal_boundary(request: Request, call_next):
        if request.url.path == "/internal/ai" or request.url.path.startswith("/internal/ai/"):
            try:
                # Authenticate before JSON parsing/validation, not merely before
                # the application method. Dependencies reuse this verified call.
                await require_service_call(request, await bearer(request))
                if request.url.path.startswith("/internal/ai/admin/"):
                    await admin.require_admin_call(request, request.state.service_call)
            except (AuthError, BoundaryError) as failure:
                return safe_error(request, failure.code, failure.status)
            # The handler runs in a task that copies this context, so its transactions carry the association scope.
            scope = tenancy.enter(await request_tenant(request, request.state.service_call))
            try:
                return await call_next(request)
            finally:
                tenancy.leave(scope)
        return await call_next(request)

    @application.exception_handler(AuthError)
    @application.exception_handler(BoundaryError)
    async def boundary_error(request: Request, exception) -> JSONResponse:
        return safe_error(request, exception.code, exception.status)

    @application.exception_handler(ExecutionError)
    async def execution_error(request: Request, exception: ExecutionError) -> JSONResponse:
        return safe_error(request, exception.code.value, domain_status(exception.code), max_question_chars=exception.max_question_chars)

    @application.exception_handler(DocumentError)
    async def document_error(request: Request, exception: DocumentError) -> JSONResponse:
        return safe_error(request, exception.code, exception.status)

    @application.exception_handler(RequestValidationError)
    async def invalid_body(request: Request, exception: RequestValidationError) -> JSONResponse:
        return safe_error(request, "AI_INVALID_REQUEST", 422)

    @application.exception_handler(PostgresError)
    async def database_unavailable(request: Request, exception: PostgresError) -> JSONResponse:
        logger.warning('database_unavailable')
        return safe_error(request, 'AI_PERSISTENCE_UNAVAILABLE', 503)

    @application.exception_handler(Exception)
    async def unexpected_error(request: Request, exception: Exception) -> JSONResponse:
        logger.error("unhandled_request_error")
        return safe_error(request, "INTERNAL_ERROR", 500)

    application.add_middleware(InternalBodyLimitMiddleware, max_bytes=settings.internal_max_body_bytes,
                               upload_max_bytes=settings.document_upload_max_bytes)
    return application
