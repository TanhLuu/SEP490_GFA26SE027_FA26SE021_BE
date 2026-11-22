"""Transaction-scoped tenant admission lock, shared by all business writers."""
import hashlib
from sqlalchemy import text


async def lock_tenant(session, tenant):
    key = int.from_bytes(hashlib.sha256(b"ai-tenant-admission:" + tenant.bytes).digest()[:8], "big", signed=True)
    await session.execute(text("SELECT pg_advisory_xact_lock(:key)"), {"key": key})
