"""Classifiers are trained on simulated or observed outcomes only: the uploaded-file source is gone."""
from alembic import op

revision = 'b9d4f1a3c702'
down_revision = 'a7c2e4f6b801'
branch_labels = None
depends_on = None


def upgrade():
    op.drop_constraint('ck_ai_engagement_models_source', 'ai_engagement_models', type_='check')
    op.create_check_constraint('ck_ai_engagement_models_source', 'ai_engagement_models', "source IN ('SYNTHETIC','OBSERVED')")


def downgrade():
    op.drop_constraint('ck_ai_engagement_models_source', 'ai_engagement_models', type_='check')
    op.create_check_constraint('ck_ai_engagement_models_source', 'ai_engagement_models', "source IN ('SYNTHETIC','CSV','OBSERVED')")
