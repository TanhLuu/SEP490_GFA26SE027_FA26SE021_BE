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
                print("Existing AI catalog retained; select its CHAT and EMBEDDING codes in deployment settings")
                return
            # Retain catalog metadata for older operators; runtime capacity comes from deployment settings.
            slots = int(os.environ.get("OLLAMA_NUM_PARALLEL", "1"))
            window = int(os.environ.get("OLLAMA_CONTEXT_LENGTH", "8192"))
            provider = AiProvider(code="ollama-local", display_name="Ollama", base_url="http://ollama:11434/v1", is_enabled=True,
                                  max_concurrency=slots)
            session.add(provider)
            await session.flush()
            session.add_all([
                AiModel(provider_id=provider.id, code="qwen2.5-3b", display_name="Qwen 2.5 3B",
                        provider_model_name="qwen2.5:3b", model_kind="CHAT", context_window=window,
                        max_output_tokens=1024, is_enabled=True),
                AiModel(provider_id=provider.id, code="qwen3-embedding-0.6b", display_name="Qwen3 Embedding 0.6B",
                        provider_model_name="qwen3-embedding:0.6b", model_kind="EMBEDDING", context_window=window,
                        is_enabled=True),
            ])
        print("Shared Ollama CHAT and EMBEDDING models registered; packages only grant capabilities and usage allowances")
    finally:
        await database.close()


if __name__ == "__main__":
    asyncio.run(bootstrap())
