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
    return JSONResponse(
        result,
        status_code=200 if available else 503,
    )
