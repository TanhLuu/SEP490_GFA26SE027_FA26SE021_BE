"""History snapshots are disposable and scoped; ownership and message count are checked in PostgreSQL first."""
from types import SimpleNamespace
from uuid import UUID

from sqlalchemy import select
from app.models import AiConversationMessage, AiExecution
from app.core.cache.redis_cache import cache_for
from app.features.assistant.assistant_policy import DOCUMENT_MODE, document_history


async def load_history(database, settings, session, request, subject, count, association_chat):
    cache = cache_for(database)
    ticket = None
    if cache is not None and settings.redis_history_seconds > 0:
        ticket = await cache.ticket(request.tenant_id, 'history', dict(
            conversation=request.conversation_id, actor=request.external_actor_id, subject=subject,
            count=count, limit=settings.conversation_history_max_messages, association=association_chat,
            mode=DOCUMENT_MODE))
        value = await cache.get(ticket)
        if isinstance(value, list) and len(value) == min(count, settings.conversation_history_max_messages):
            try:
                rows = [SimpleNamespace(**{**row, 'execution_id': UUID(row['execution_id'])}) for row in value]
                if all(row.role in {'USER', 'ASSISTANT'} and isinstance(row.content, str)
                       and isinstance(row.citations, list) and isinstance(row.turn_kind, str) for row in rows):
                    return document_history(rows) if association_chat else rows
            except (ValueError, TypeError, KeyError, AttributeError):
                pass
    history = (await session.scalars(select(AiConversationMessage).where(
        AiConversationMessage.conversation_id == request.conversation_id).order_by(
        AiConversationMessage.sequence_number.desc()).limit(settings.conversation_history_max_messages))).all()
    if association_chat and history:
        kinds = dict((await session.execute(select(AiExecution.id, AiExecution.prompt_version).where(
            AiExecution.id.in_({row.execution_id for row in history})))).all())
        for row in history:
            row.turn_kind = kinds.get(row.execution_id) or ''
    if cache is not None:
        await cache.put(ticket, [dict(role=row.role, content=row.content, citations=row.citations or [],
            execution_id=str(row.execution_id), turn_kind=getattr(row, 'turn_kind', '')) for row in history],
            settings.redis_history_seconds)
    return document_history(history) if association_chat else history
