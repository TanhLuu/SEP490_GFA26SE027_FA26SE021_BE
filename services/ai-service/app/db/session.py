import asyncio

from sqlalchemy import text
from sqlalchemy.ext.asyncio import async_sessionmaker, create_async_engine
from sqlalchemy.pool import NullPool

from app.db.tenancy import TenantSchemas, TenantSession


class Database:
    def __init__(self, connection_string: str | None):
        self.schemas = TenantSchemas()
        self.redis_cache = None
        self.provider_capacity = None  # Shared by factories; never one gate per HTTP request.
        self.pending_measure_batches = {}  # Concurrent, same-tenant comparisons only.
        self.pending_document_checks = {}  # In-flight signals only, never answers or conversation data.
        self.assistant_capacity = None  # Bounded turns; waiting requests never open conversation/cache locks.
        # Engine construction is lazy: it does not open a connection.
        self.engine = create_async_engine(
            connection_string, pool_pre_ping=True,
            connect_args={"timeout": 3, "command_timeout": 3},
            hide_parameters=True,
        ) if connection_string else None
        # Every transaction carries the association scope (row-level security, association schema); see app.db.tenancy.
        self.sessions = async_sessionmaker(self.engine, expire_on_commit=False, sync_session_class=TenantSession,
            info={"tenant_schemas": self.schemas}) if self.engine else None
        # Session advisory locks need a dedicated connection across the provider
        # call. Never consume the normal ORM pool or return a locked session to it.
        self.conversation_locks = create_async_engine(connection_string, poolclass=NullPool,
            connect_args={"timeout": 3, "command_timeout": 3}, hide_parameters=True) if connection_string else None

    async def is_ready(self) -> bool:
        if self.engine is None:
            return False
        try:
            async with asyncio.timeout(4):
                async with self.engine.connect() as connection:
                    await connection.execute(text("SELECT 1"))
            return True
        except Exception:
            # Expected dependency outages never expose driver/SQL exception text.
            return False

    async def close(self) -> None:
        if self.conversation_locks is not None:
            await self.conversation_locks.dispose()
        if self.engine is not None:
            await self.engine.dispose()
