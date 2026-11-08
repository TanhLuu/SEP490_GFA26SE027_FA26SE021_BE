"""Super Admin management of the member classifiers: data source, training parameters, author, threshold curve and a
manually moved alert threshold. Existing rows are backfilled as synthetic, trained-threshold models.
"""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql

revision = 'd8a2c4e6f135'
down_revision = 'c5e8a1f3d920'
branch_labels = None
depends_on = None

TABLE = 'ai_engagement_models'


def upgrade():
    op.add_column(TABLE, sa.Column('trained_threshold', sa.Float(), nullable=True))
    op.add_column(TABLE, sa.Column('threshold_source', sa.String(length=8), server_default='TRAINED', nullable=False))
    op.add_column(TABLE, sa.Column('threshold_curve', postgresql.JSONB(astext_type=sa.Text()), server_default=sa.text("'[]'::jsonb"), nullable=False))
    op.add_column(TABLE, sa.Column('source', sa.String(length=16), server_default='SYNTHETIC', nullable=False))
    op.add_column(TABLE, sa.Column('parameters', postgresql.JSONB(astext_type=sa.Text()), server_default=sa.text("'{}'::jsonb"), nullable=False))
    op.add_column(TABLE, sa.Column('created_by_account_id', sa.Uuid(), nullable=True))
    op.execute(f"UPDATE {TABLE} SET trained_threshold = threshold, source = CASE WHEN synthetic THEN 'SYNTHETIC' ELSE 'CSV' END")
    op.alter_column(TABLE, 'trained_threshold', nullable=False)
    for column in ('threshold_source', 'threshold_curve', 'source', 'parameters'):
        op.alter_column(TABLE, column, server_default=None)
    op.create_check_constraint('ck_ai_engagement_models_source', TABLE, "source IN ('SYNTHETIC','CSV')")
    op.create_check_constraint('ck_ai_engagement_models_threshold_source', TABLE, "threshold_source IN ('TRAINED','MANUAL')")
    op.create_check_constraint('ck_ai_engagement_models_trained_threshold', TABLE, 'trained_threshold > 0 AND trained_threshold < 1')
    op.create_check_constraint('ck_ai_engagement_models_settings_json', TABLE,
                               "jsonb_typeof(parameters) = 'object' AND jsonb_typeof(threshold_curve) = 'array'")


def downgrade():
    for name in ('ck_ai_engagement_models_settings_json', 'ck_ai_engagement_models_trained_threshold',
                 'ck_ai_engagement_models_threshold_source', 'ck_ai_engagement_models_source'):
        op.drop_constraint(name, TABLE, type_='check')
    # A manually moved threshold goes back to the trained one; the columns' history is not kept.
    op.execute(f"UPDATE {TABLE} SET threshold = trained_threshold")
    for column in ('created_by_account_id', 'parameters', 'source', 'threshold_curve', 'threshold_source', 'trained_threshold'):
        op.drop_column(TABLE, column)
