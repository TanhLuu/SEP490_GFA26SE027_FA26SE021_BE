"""Registry of trained member non-renewal classifiers (Logistic Regression / Random Forest), platform-wide.

Only one revision is active. Artifacts are bounded JSON (coefficients or tree arrays), never pickled objects.
"""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql

revision = 'c5e8a1f3d920'
down_revision = 'b7d2f9a4c615'
branch_labels = None
depends_on = None


def upgrade():
    op.create_table('ai_engagement_models',
        sa.Column('id', sa.Uuid(), nullable=False),
        sa.Column('model_version', sa.String(length=64), nullable=False),
        sa.Column('feature_version', sa.String(length=32), nullable=False),
        sa.Column('selected_algorithm', sa.String(length=32), nullable=False),
        sa.Column('threshold', sa.Float(), nullable=False),
        sa.Column('logistic_regression', postgresql.JSONB(astext_type=sa.Text()), nullable=False),
        sa.Column('random_forest', postgresql.JSONB(astext_type=sa.Text()), nullable=False),
        sa.Column('metrics', postgresql.JSONB(astext_type=sa.Text()), nullable=False),
        sa.Column('training_rows', sa.Integer(), nullable=False),
        sa.Column('positive_rows', sa.Integer(), nullable=False),
        sa.Column('synthetic', sa.Boolean(), nullable=False),
        sa.Column('is_active', sa.Boolean(), nullable=False),
        sa.Column('trained_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
        sa.CheckConstraint("selected_algorithm IN ('logistic_regression','random_forest')", name='ck_ai_engagement_models_algorithm'),
        sa.CheckConstraint('threshold > 0 AND threshold < 1', name='ck_ai_engagement_models_threshold'),
        sa.CheckConstraint('training_rows > 0 AND positive_rows > 0 AND positive_rows < training_rows', name='ck_ai_engagement_models_rows'),
        sa.CheckConstraint("jsonb_typeof(logistic_regression) = 'object' AND jsonb_typeof(random_forest) = 'object' AND jsonb_typeof(metrics) = 'object'",
                           name='ck_ai_engagement_models_json'),
        sa.PrimaryKeyConstraint('id', name='pk_ai_engagement_models'),
        sa.UniqueConstraint('model_version', name='uq_ai_engagement_models_model_version'))
    op.create_index('uq_ai_engagement_models_active', 'ai_engagement_models', ['is_active'], unique=True,
                    postgresql_where=sa.text('is_active'))


def downgrade():
    op.drop_index('uq_ai_engagement_models_active', table_name='ai_engagement_models')
    op.drop_table('ai_engagement_models')
