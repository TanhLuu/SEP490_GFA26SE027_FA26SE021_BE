"""Bound transport bytes before business parsing; never buffer an unlimited body."""
from collections import deque

from starlette.datastructures import Headers, MutableHeaders
from starlette.requests import Request

from app.api.errors import safe_error
from app.core.errors import BoundaryError
from app.api.dependencies.service_auth import bearer, require_service_call
from app.auth.service_jwt import AuthError
from app.documents.upload import UPLOAD_PATHS, MULTIPART_OVERHEAD_BYTES


class InternalBodyLimitMiddleware:
    def __init__(self, app, max_bytes: int, upload_max_bytes: int):
        self.app, self.max_bytes, self.upload_max_bytes = app, max_bytes, upload_max_bytes

    async def __call__(self, scope, receive, send):
        path = scope.get("path", "")
        if scope["type"] != "http" or not (path == "/internal/ai" or path.startswith("/internal/ai/")):
            return await self.app(scope, receive, send)

        async def no_store(message):
            if message["type"] == "http.response.start":
                MutableHeaders(scope=message)["Cache-Control"] = "no-store"
            await send(message)

        async def reject(code, status):
            await safe_error(Request(scope), code, status)(scope, receive, no_store)

        is_upload = path in UPLOAD_PATHS and scope.get("method") == "POST"
        is_candidate_projection = path == "/internal/ai/match-candidates" and scope.get("method") == "PUT"
        # Authenticate upload before receiving body or allocating parser/spool
        # resources. JSON endpoints preserve the previous outer byte limit.
        if is_upload or is_candidate_projection or path.startswith("/internal/ai/admin/"):
            request = Request(scope)
            try:
                await require_service_call(request, await bearer(request))
            except (AuthError, BoundaryError) as failure:
                return await reject(failure.code, failure.status)
        maximum = self.upload_max_bytes + MULTIPART_OVERHEAD_BYTES if is_upload else self.max_bytes
        if is_candidate_projection:
            maximum = max(maximum, 4 * 1048576)  # Structured, authenticated batches; never truncate later posts.
        if path == "/internal/ai/admin/engagement-models/train":
            maximum = max(maximum, 2 * 1048576 + 4096)  # Authenticated Super Admin CSV of observed renewal outcomes.
        too_large = "AI_DOCUMENT_FILE_TOO_LARGE" if is_upload else "AI_REQUEST_TOO_LARGE"

        lengths = Headers(scope=scope).getlist("content-length")
        if lengths:
            if len(lengths) != 1 or not lengths[0].isascii() or not lengths[0].isdigit() or len(lengths[0]) > 20:
                return await reject("AI_INVALID_HEADERS", 400)
            if int(lengths[0]) > maximum:
                return await reject(too_large, 413)
        body, total = bytearray(), 0
        while True:
            message = await receive()
            if message["type"] == "http.disconnect":
                return
            chunk = message.get("body", b"")
            total += len(chunk)
            if total > maximum:
                return await reject(too_large, 413)
            body.extend(chunk)
            if not message.get("more_body", False):
                break
        # One bounded replay frame avoids unbounded overhead from tiny/empty chunks.
        frames = deque([{"type":"http.request", "body":bytes(body), "more_body":False}])
        async def bounded_receive():
            return frames.popleft() if frames else await receive()
        await self.app(scope, bounded_receive, no_store)
