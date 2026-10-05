"""Initial four-table AI metadata foundation; no external domain ownership."""
from alembic import op
import sqlalchemy as sa

revision = "20261004000001_initial_ai_schema"
down_revision = None
branch_labels = None
depends_on = None


def identity_timestamps():
    return [
        sa.Column("id", sa.Uuid(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False),
        sa.Column("updated_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False),
    ]


def upgrade():
    op.create_table("ai_providers",
        *identity_timestamps(),
        sa.Column("code", sa.String(64), nullable=False),
        sa.Column("display_name", sa.String(128), nullable=False),
        sa.Column("provider_kind", sa.String(16), nullable=False),
        sa.Column("base_url", sa.String(512)),
        sa.Column("secret_reference", sa.String(255)),
        sa.Column("is_enabled", sa.Boolean(), nullable=False, server_default=sa.false()),
        sa.PrimaryKeyConstraint("id", name="pk_ai_providers"),
        sa.UniqueConstraint("code", name="uq_ai_providers_code"),
        sa.CheckConstraint("provider_kind IN ('REMOTE', 'LOCAL')", name="ck_ai_providers_kind"),
    )
    op.create_table("ai_models",
        *identity_timestamps(),
        sa.Column("provider_id", sa.Uuid(), nullable=False),
        sa.Column("code", sa.String(64), nullable=False),
        sa.Column("display_name", sa.String(128), nullable=False),
        sa.Column("provider_model_name", sa.String(128), nullable=False),
        sa.Column("model_kind", sa.String(32), nullable=False),
        sa.Column("context_window", sa.Integer()),
        sa.Column("max_output_tokens", sa.Integer()),
        sa.Column("is_enabled", sa.Boolean(), nullable=False, server_default=sa.false()),
        sa.PrimaryKeyConstraint("id", name="pk_ai_models"),
        sa.ForeignKeyConstraint(["provider_id"], ["ai_providers.id"], ondelete="RESTRICT", name="fk_ai_models_provider_id"),
        sa.UniqueConstraint("provider_id", "code", name="uq_ai_models_provider_code"),
        sa.UniqueConstraint("provider_id", "provider_model_name", name="uq_ai_models_provider_identity"),
        sa.CheckConstraint("model_kind IN ('CHAT', 'EMBEDDING')", name="ck_ai_models_kind"),
        sa.CheckConstraint("context_window > 0", name="ck_ai_models_context_window"),
        sa.CheckConstraint("max_output_tokens > 0", name="ck_ai_models_max_output_tokens"),
    )
    op.create_table("ai_executions",
        *identity_timestamps(),
        sa.Column("tenant_id", sa.Uuid(), nullable=False),
        sa.Column("capability", sa.String(64), nullable=False),
        sa.Column("provider_id", sa.Uuid()), sa.Column("model_id", sa.Uuid()),
        sa.Column("correlation_id", sa.String(128), nullable=False),
        sa.Column("idempotency_key", sa.String(128)),
        sa.Column("status", sa.String(16), nullable=False),
        sa.Column("started_at", sa.DateTime(timezone=True)),
        sa.Column("completed_at", sa.DateTime(timezone=True)),
        sa.Column("input_tokens", sa.Integer()), sa.Column("output_tokens", sa.Integer()),
        sa.Column("total_tokens", sa.Integer()), sa.Column("error_code", sa.String(64)),
        sa.PrimaryKeyConstraint("id", name="pk_ai_executions"),
        sa.ForeignKeyConstraint(["provider_id"], ["ai_providers.id"], ondelete="RESTRICT", name="fk_ai_executions_provider_id"),
        sa.ForeignKeyConstraint(["model_id"], ["ai_models.id"], ondelete="RESTRICT", name="fk_ai_executions_model_id"),
        sa.UniqueConstraint("tenant_id", "idempotency_key", name="uq_ai_executions_tenant_idempotency"),
        sa.CheckConstraint("status IN ('PENDING', 'RUNNING', 'SUCCEEDED', 'FAILED', 'CANCELLED')", name="ck_ai_executions_status"),
        sa.CheckConstraint("input_tokens >= 0", name="ck_ai_executions_input_tokens"),
        sa.CheckConstraint("output_tokens >= 0", name="ck_ai_executions_output_tokens"),
        sa.CheckConstraint("total_tokens >= 0", name="ck_ai_executions_total_tokens"),
        sa.CheckConstraint("completed_at >= started_at", name="ck_ai_executions_time_order"),
    )
    op.create_index("ix_ai_executions_tenant_id", "ai_executions", ["tenant_id"])
    op.create_index("ix_ai_executions_correlation_id", "ai_executions", ["correlation_id"])
    op.create_table("ai_tenant_configurations",
        *identity_timestamps(),
        sa.Column("tenant_id", sa.Uuid(), nullable=False),
        sa.Column("default_provider_id", sa.Uuid()), sa.Column("default_model_id", sa.Uuid()),
        sa.Column("is_enabled", sa.Boolean(), nullable=False, server_default=sa.true()),
        sa.Column("max_output_tokens", sa.Integer()),
        sa.PrimaryKeyConstraint("id", name="pk_ai_tenant_configurations"),
        sa.ForeignKeyConstraint(["default_provider_id"], ["ai_providers.id"], ondelete="RESTRICT", name="fk_ai_tenant_configurations_default_provider_id"),
        sa.ForeignKeyConstraint(["default_model_id"], ["ai_models.id"], ondelete="RESTRICT", name="fk_ai_tenant_configurations_default_model_id"),
        sa.UniqueConstraint("tenant_id", name="uq_ai_tenant_configurations_tenant_id"),
        sa.CheckConstraint("max_output_tokens > 0", name="ck_ai_tenant_configurations_max_output_tokens"),
    )


def downgrade():
    op.drop_table("ai_tenant_configurations")
    op.drop_table("ai_executions")
    op.drop_table("ai_models")
    op.drop_table("ai_providers")
