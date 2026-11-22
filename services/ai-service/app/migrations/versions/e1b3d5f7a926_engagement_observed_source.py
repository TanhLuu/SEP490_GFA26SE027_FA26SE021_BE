"""Allow classifiers trained on outcomes pooled by Insights from consenting associations (source OBSERVED)."""
from alembic import op

revision = 'e1b3d5f7a926'
down_revision = 'd8a2c4e6f135'
branch_labels = None
depends_on = None


def upgrade():
    op.drop_constraint('ck_ai_engagement_models_source', 'ai_engagement_models', type_='check')
    op.create_check_constraint('ck_ai_engagement_models_source', 'ai_engagement_models', "source IN ('SYNTHETIC','CSV','OBSERVED')")


def downgrade():
    # Observed models are kept as uploaded-file models (same meaning: real outcomes).
    op.execute("UPDATE ai_engagement_models SET source = 'CSV' WHERE source = 'OBSERVED'")
    op.drop_constraint('ck_ai_engagement_models_source', 'ai_engagement_models', type_='check')
    op.create_check_constraint('ck_ai_engagement_models_source', 'ai_engagement_models', "source IN ('SYNTHETIC','CSV')")
