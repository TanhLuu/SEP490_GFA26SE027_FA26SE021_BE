"""Dedicated boolean Platform entitlement projection; no external FK."""
from alembic import op
import sqlalchemy as sa

revision = "c83a420f1901"
down_revision = "b7d402ce18a9"
branch_labels = None
depends_on = None


def upgrade():
    op.create_table("ai_entitlement_projections",
        sa.Column("tenant_id", sa.Uuid(), nullable=False),
        sa.Column("capability_code", sa.String(120), nullable=False),
        sa.Column("is_entitled", sa.Boolean(), nullable=False),
        sa.Column("effective_from", sa.DateTime(timezone=True), nullable=True),
        sa.Column("effective_until", sa.DateTime(timezone=True), nullable=True),
        sa.Column("source_subscription_id", sa.Uuid(), nullable=True),
        sa.Column("source_plan_version_id", sa.Uuid(), nullable=True),
        sa.Column("source_revision", sa.BigInteger(), nullable=False),
        sa.Column("source_evaluated_at", sa.DateTime(timezone=True), nullable=False),
        sa.Column("synced_at", sa.DateTime(timezone=True), server_default=sa.text("now()"), nullable=False),
        sa.PrimaryKeyConstraint("tenant_id", "capability_code", name="pk_ai_entitlement_projections"),
        sa.CheckConstraint("capability_code = 'AI_ACCESS'", name="ck_ai_entitlement_projections_capability"),
        sa.CheckConstraint("source_revision > 0", name="ck_ai_entitlement_projections_revision"),
        sa.CheckConstraint("effective_until IS NULL OR effective_from IS NULL OR effective_until > effective_from", name="ck_ai_entitlement_projections_window"),
        sa.CheckConstraint("NOT is_entitled OR (effective_until IS NOT NULL AND source_subscription_id IS NOT NULL AND source_plan_version_id IS NOT NULL)", name="ck_ai_entitlement_projections_allow"))


def downgrade():
    op.drop_table("ai_entitlement_projections")
