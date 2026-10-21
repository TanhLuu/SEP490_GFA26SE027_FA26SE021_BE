"""Remove unused tenant settings; package entitlements remain authoritative."""
from alembic import op
import sqlalchemy as sa

revision = "7c84d2a109ef"
down_revision = "f92e5bac7318"
branch_labels = None
depends_on = None


def upgrade():
    # asyncpg accepts one command per prepared execution; retain the same transaction and guard.
    op.execute("LOCK TABLE ai_tenant_configurations IN ACCESS EXCLUSIVE MODE")
    op.execute("""
        DO $cleanup$
        BEGIN
            IF EXISTS (SELECT 1 FROM ai_tenant_configurations) THEN
                RAISE EXCEPTION 'Cleanup stopped: retired tenant settings require explicit review and archival';
            END IF;
        END $cleanup$;
    """)
    op.drop_table("ai_tenant_configurations")


def downgrade():
    # Recreate storage only. Restoring removed data requires the pre-migration backup.
    op.create_table(
        "ai_tenant_configurations",
        sa.Column("tenant_id", sa.Uuid(), nullable=False),
        sa.Column("default_provider_id", sa.Uuid(), nullable=True),
        sa.Column("default_model_id", sa.Uuid(), nullable=True),
        sa.Column("is_enabled", sa.Boolean(), server_default=sa.true(), nullable=False),
        sa.Column("max_output_tokens", sa.Integer(), nullable=True),
        sa.Column("daily_total_token_budget", sa.BigInteger(), nullable=True),
        sa.Column("monthly_total_token_budget", sa.BigInteger(), nullable=True),
        sa.Column("id", sa.Uuid(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False),
        sa.Column("updated_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False),
        sa.PrimaryKeyConstraint("id", name="pk_ai_tenant_configurations"),
        sa.UniqueConstraint("tenant_id", name="uq_ai_tenant_configurations_tenant_id"),
        sa.ForeignKeyConstraint(["default_provider_id"], ["ai_providers.id"], name="fk_ai_tenant_configurations_default_provider_id", ondelete="RESTRICT"),
        sa.ForeignKeyConstraint(["default_model_id"], ["ai_models.id"], name="fk_ai_tenant_configurations_default_model_id", ondelete="RESTRICT"),
        sa.CheckConstraint("max_output_tokens > 0", name="ck_ai_tenant_configurations_max_output_tokens"),
        sa.CheckConstraint("daily_total_token_budget > 0", name="ck_ai_tenant_configurations_daily_budget"),
        sa.CheckConstraint("monthly_total_token_budget > 0", name="ck_ai_tenant_configurations_monthly_budget"),
    )
