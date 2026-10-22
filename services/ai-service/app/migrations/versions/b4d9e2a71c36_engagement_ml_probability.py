"""ML risk probability stored with each engagement analysis, so idempotent replies replay the original estimate.

Nullable columns only: existing analyses keep NULL (rules-only) and no row is changed."""
from alembic import op
import sqlalchemy as sa

revision = 'b4d9e2a71c36'
down_revision = 'a21e7d640b98'
branch_labels = None
depends_on = None

CHECK = ("(risk_probability IS NULL AND ml_model_version IS NULL"
         " AND (ml_status IS NULL OR ml_status IN ('RULES_ONLY','MODEL_UNAVAILABLE','INSUFFICIENT_DATA')))"
         " OR (risk_probability IS NOT NULL AND risk_probability BETWEEN 0 AND 1 AND ml_model_version IS NOT NULL"
         " AND btrim(ml_model_version) <> '' AND ml_status IN ('PREDICTED','DEMO_PREDICTED'))")


def upgrade():
    op.add_column('ai_engagement_analyses', sa.Column('risk_probability', sa.Numeric(9, 8), nullable=True))
    op.add_column('ai_engagement_analyses', sa.Column('ml_model_version', sa.String(128), nullable=True))
    op.add_column('ai_engagement_analyses', sa.Column('ml_status', sa.String(32), nullable=True))
    op.create_check_constraint('ck_ai_engagement_analyses_ml', 'ai_engagement_analyses', CHECK)


def downgrade():
    op.drop_constraint('ck_ai_engagement_analyses_ml', 'ai_engagement_analyses', type_='check')
    op.drop_column('ai_engagement_analyses', 'ml_status')
    op.drop_column('ai_engagement_analyses', 'ml_model_version')
    op.drop_column('ai_engagement_analyses', 'risk_probability')
