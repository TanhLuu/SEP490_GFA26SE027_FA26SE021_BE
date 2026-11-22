"""Register the bundled models for a fresh Compose database, without changing an existing catalog."""
import asyncio
import os

from sqlalchemy import select, text

from app.core.config import Settings
from app.db.session import Database
from app.db.startup import initialize_database
from app.models import AiModel, AiProvider


async def bootstrap():
    enabled = os.environ.get("AI_BOOTSTRAP_LOCAL_MODELS", "true").lower()
    if enabled not in {"true", "false"}:
        raise ValueError("AI_BOOTSTRAP_LOCAL_MODELS must be true or false")
    if enabled == "false":
        print("Local AI catalog bootstrap disabled")
        return
    settings = Settings()
    await initialize_database(settings)
    database = Database(settings.connection_string.get_secret_value())
    try:
        async with database.sessions() as session, session.begin():
            await session.execute(text("SELECT pg_advisory_xact_lock(hashtext('bizconnect:local-ai-catalog'))"))
            if await session.scalar(select(AiProvider.id).limit(1)) is not None:
                print("Existing AI catalog retained; configure Ollama URL in AI administration if needed")
                return
            provider = AiProvider(code="ollama-local", display_name="Ollama", base_url="http://ollama:11434/v1", is_enabled=True)
            session.add(provider)
            await session.flush()
            session.add_all([
                AiModel(provider_id=provider.id, code="qwen2.5-3b", display_name="Qwen 2.5 3B",
                        provider_model_name="qwen2.5:3b", model_kind="CHAT", context_window=8192,
                        max_output_tokens=1024, is_enabled=True),
                AiModel(provider_id=provider.id, code="nomic-embed-text", display_name="Nomic Embed Text",
                        provider_model_name="nomic-embed-text", model_kind="EMBEDDING", context_window=8192,
                        is_enabled=True),
            ])
        print("Local Ollama provider and two models registered; assign models to a package in AI administration")
    finally:
        await database.close()


if __name__ == "__main__":
    asyncio.run(bootstrap())
