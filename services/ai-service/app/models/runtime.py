"""The shared physical model pair; no usage policy or purchased allowances."""
from uuid import UUID

from sqlalchemy import CheckConstraint, ForeignKey, Integer, Uuid
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base


class AiRuntimeModels(Base):
    __tablename__ = 'ai_runtime_models'
    __table_args__ = (CheckConstraint('id = 1', name='ck_ai_runtime_models_singleton'),)
    id: Mapped[int] = mapped_column(Integer, primary_key=True, autoincrement=False)
    chat_model_id: Mapped[UUID] = mapped_column(Uuid, ForeignKey('ai_models.id', ondelete='RESTRICT'))
    embedding_model_id: Mapped[UUID] = mapped_column(Uuid, ForeignKey('ai_models.id', ondelete='RESTRICT'))
