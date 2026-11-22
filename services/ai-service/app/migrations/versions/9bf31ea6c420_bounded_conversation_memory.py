"""Bounded conversation memory; published migrations remain unchanged."""
from alembic import op
import sqlalchemy as sa

revision = "9bf31ea6c420"
down_revision = "6822b9193ee8"
branch_labels = None
depends_on = None


def upgrade():
    op.create_table("ai_conversations",
        sa.Column("tenant_id", sa.Uuid(), nullable=False),
        sa.Column("owner_service_subject", sa.String(128), nullable=False),
        sa.Column("external_actor_id", sa.String(128), nullable=False),
        sa.Column("is_active", sa.Boolean(), server_default=sa.text("true"), nullable=False),
        sa.Column("expires_at", sa.DateTime(timezone=True), nullable=False),
        sa.Column("id", sa.Uuid(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), server_default=sa.text("now()"), nullable=False),
        sa.Column("updated_at", sa.DateTime(timezone=True), server_default=sa.text("now()"), nullable=False),
        sa.CheckConstraint("owner_service_subject ~ '^[A-Za-z0-9._:-]{1,128}$'", name="ck_ai_conversations_owner"),
        sa.CheckConstraint("external_actor_id ~ '^[A-Za-z0-9._:-]{1,128}$'", name="ck_ai_conversations_actor"),
        sa.CheckConstraint("expires_at > created_at AND expires_at <= created_at + interval '90 days'", name="ck_ai_conversations_expiry"),
        sa.PrimaryKeyConstraint("id", name="pk_ai_conversations"))
    op.create_index("ix_ai_conversations_ownership", "ai_conversations", ["tenant_id", "owner_service_subject", "external_actor_id"])
    op.create_index("ix_ai_conversations_active_expiry", "ai_conversations", ["is_active", "expires_at"])
    op.create_index("ix_ai_conversations_retention", "ai_conversations", ["updated_at"])
    op.create_table("ai_conversation_messages",
        sa.Column("id", sa.Uuid(), nullable=False),
        sa.Column("conversation_id", sa.Uuid(), nullable=False),
        sa.Column("sequence_number", sa.Integer(), nullable=False),
        sa.Column("role", sa.String(16), nullable=False),
        sa.Column("content", sa.Text(), nullable=False),
        sa.Column("content_sha256", sa.CHAR(64), nullable=False),
        sa.Column("execution_id", sa.Uuid(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), server_default=sa.text("now()"), nullable=False),
        sa.CheckConstraint("sequence_number > 0", name="ck_ai_conversation_messages_sequence"),
        sa.CheckConstraint("role IN ('USER','ASSISTANT')", name="ck_ai_conversation_messages_role"),
        sa.CheckConstraint("content ~ '[^[:space:]]' AND char_length(content) <= 8000", name="ck_ai_conversation_messages_content"),
        sa.CheckConstraint("content_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_conversation_messages_hash"),
        sa.ForeignKeyConstraint(["conversation_id"], ["ai_conversations.id"], name="fk_ai_conversation_messages_conversation_id", ondelete="RESTRICT"),
        sa.ForeignKeyConstraint(["execution_id"], ["ai_executions.id"], name="fk_ai_conversation_messages_execution_id", ondelete="RESTRICT"),
        sa.PrimaryKeyConstraint("id", name="pk_ai_conversation_messages"),
        sa.UniqueConstraint("conversation_id", "sequence_number", name="uq_ai_conversation_messages_sequence"),
        sa.UniqueConstraint("conversation_id", "execution_id", "role", name="uq_ai_conversation_messages_turn"))
    op.create_index("ix_ai_conversation_messages_execution", "ai_conversation_messages", ["execution_id"])


def downgrade():
    op.drop_table("ai_conversation_messages")
    op.drop_table("ai_conversations")
