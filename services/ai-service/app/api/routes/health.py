from fastapi import APIRouter, Request
from fastapi.responses import JSONResponse

router = APIRouter(tags=["Health"])


@router.get("/health")
async def health() -> dict[str, str]:
    return {"status": "healthy", "service": "ai-service"}


@router.get("/health/ready", responses={503: {"description": "Database or configured local models unavailable"}})
async def ready(request: Request) -> JSONResponse:
    available = await request.app.state.database.is_ready()
    result = {"status": "ready" if available else "not_ready", "service": "ai-service"}
    models = getattr(request.app.state, 'local_models', None)
    if models is not None and models.status != 'disabled':
        models_available = await models.ensure_ready()
        result['local_models'] = models.status
        result['local_model_count'] = models.model_count
        available = available and models_available
        result['status'] = 'ready' if available else 'not_ready'
    cache = getattr(request.app.state.database, 'redis_cache', None)
    if cache is not None and cache.enabled:
        result['cache'] = 'available' if await cache.available() else 'degraded'
    if available and request.app.state.database.schemas.isolated:
        # Association schemas: "current", or "degraded" while one is FAILED or behind the association chain.
        from app.db.tenant_storage import storage_status
        result['tenant_storage'] = await storage_status(request.app.state.database)
    return JSONResponse(
        result,
        status_code=200 if available else 503,
    )
