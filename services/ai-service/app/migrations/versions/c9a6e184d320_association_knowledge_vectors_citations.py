"""Derived document vectors and evidence saved with assistant messages."""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql
from app.models.context import ContextVectorType

revision = "c9a6e184d320"
down_revision = "7c3e5a91d204"
branch_labels = None
depends_on = None


def upgrade():
    op.execute("CREATE EXTENSION IF NOT EXISTS vector")
    op.add_column("ai_conversation_messages", sa.Column("citations", postgresql.JSONB(), server_default=sa.text("'[]'::jsonb"), nullable=False))
    op.create_table("ai_context_embeddings",
        sa.Column("chunk_id", sa.Uuid(), nullable=False),
        sa.Column("model_id", sa.Uuid(), nullable=False),
        sa.Column("model_identity", sa.CHAR(64), nullable=False),
        sa.Column("embedding", ContextVectorType(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False),
        sa.PrimaryKeyConstraint("chunk_id", "model_id", "model_identity"),
        sa.ForeignKeyConstraint(["chunk_id"], ["ai_context_chunks.id"], ondelete="CASCADE"),
        sa.ForeignKeyConstraint(["model_id"], ["ai_models.id"], ondelete="RESTRICT"),
        sa.CheckConstraint("vector_dims(embedding) > 0", name="ck_ai_context_embeddings_dimension"))


def downgrade():
    op.drop_table("ai_context_embeddings")
    op.drop_column("ai_conversation_messages", "citations")
    # Extension may serve other projections; never drop it here.
