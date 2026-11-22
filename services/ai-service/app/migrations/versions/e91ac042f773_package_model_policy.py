"""Signed package model priority; NULL retains legacy operational defaults."""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql
revision = "e91ac042f773"
down_revision = "d1e49ad67302"
branch_labels = None
depends_on = None


def upgrade():
    op.add_column("ai_entitlement_projections", sa.Column("ai_models", postgresql.JSONB(none_as_null=True), nullable=True))
    op.create_check_constraint("ck_ai_entitlement_projections_models", "ai_entitlement_projections",
        "ai_models IS NULL OR (jsonb_typeof(ai_models) = 'array' AND jsonb_array_length(ai_models) <= 8)")


def downgrade():
    op.drop_constraint("ck_ai_entitlement_projections_models", "ai_entitlement_projections", type_="check")
    op.drop_column("ai_entitlement_projections", "ai_models")
