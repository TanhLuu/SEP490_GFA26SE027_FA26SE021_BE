"""Packages no longer bind AI models: every association uses the shared pair in ai_runtime_models.

The per-package model list on entitlement projections is dropped; Platform Tenant no longer sends it.
"""
import sqlalchemy as sa
from alembic import op
from sqlalchemy.dialects import postgresql

revision = 'a3d6f1c8e402'
down_revision = 'f9a2c7d4b810'
branch_labels = None
depends_on = None


def upgrade():
    op.drop_constraint('ck_ai_entitlement_projections_models', 'ai_entitlement_projections', type_='check')
    op.drop_column('ai_entitlement_projections', 'ai_models')


def downgrade():
    # The former package model lists are not restored.
    op.add_column('ai_entitlement_projections', sa.Column('ai_models', postgresql.JSONB(none_as_null=True), nullable=True))
    op.create_check_constraint('ck_ai_entitlement_projections_models', 'ai_entitlement_projections',
                               "ai_models IS NULL OR (jsonb_typeof(ai_models) = 'array' AND jsonb_array_length(ai_models) <= 8)")
