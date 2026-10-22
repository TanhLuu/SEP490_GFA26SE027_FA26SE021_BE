from fastapi import APIRouter, Request
from fastapi.responses import JSONResponse

router = APIRouter(tags=["Health"])


@router.get("/health")
async def health() -> dict[str, str]:
    return {"status": "healthy", "service": "ai-service"}


@router.get("/health/ready", responses={503: {"description": "Database unavailable"}})
async def ready(request: Request) -> JSONResponse:
    available = await request.app.state.database.is_ready()
    result = {"status": "ready" if available else "not_ready", "service": "ai-service"}
    cache = getattr(request.app.state.database, 'redis_cache', None)
    if cache is not None and cache.enabled:
        result['cache'] = 'available' if (await cache.status())['available'] else 'degraded'
    if available and request.app.state.database.schemas.isolated:
        # Association schemas: "current", or "degraded" while one is FAILED or behind the association chain.
        from app.db.tenant_storage import storage_status
        result['tenant_storage'] = await storage_status(request.app.state.database)
    return JSONResponse(
        result,
        status_code=200 if available else 503,
    )
