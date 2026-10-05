from fastapi import APIRouter, Request

from app import __version__

router = APIRouter(tags=["System"])


@router.get("/api/system/info")
async def info(request: Request) -> dict[str, str]:
    return {"service": "ai-service", "version": __version__, "environment": request.app.state.settings.environment}
