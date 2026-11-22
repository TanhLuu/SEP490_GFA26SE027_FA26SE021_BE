"""Keep only the current AI usage configuration, without revision metadata.

Upgrade retains the configuration with the highest old version. Downgrade restores
the old structure with one synthetic revision; historical rows and their metadata
can only be recovered from a pre-upgrade backup.
"""
import sqlalchemy as sa
from alembic import op
from sqlalchemy.dialects import postgresql

revision = 'f6c8a1d3e205'
down_revision = 'e1b3d5f7a926'
branch_labels = None
depends_on = None


def upgrade():
    op.create_table('ai_usage_policy',
        sa.Column('id', sa.Integer(), primary_key=True, autoincrement=False),
        sa.Column('configuration', postgresql.JSONB(), nullable=False),
        sa.CheckConstraint('id = 1', name='ck_ai_usage_policy_singleton'))
    op.execute('INSERT INTO public.ai_usage_policy (id, configuration) '
               'SELECT 1, configuration FROM public.ai_usage_policy_revisions ORDER BY version DESC LIMIT 1')
    op.drop_table('ai_usage_policy_revisions')


def downgrade():
    op.create_table('ai_usage_policy_revisions',
        sa.Column('id', sa.Uuid(), primary_key=True),
        sa.Column('version', sa.Integer(), nullable=False, unique=True),
        sa.Column('actor_account_id', sa.Uuid(), nullable=False),
        sa.Column('configuration', postgresql.JSONB(), nullable=False),
        sa.Column('created_at', sa.DateTime(timezone=True), nullable=False),
        sa.CheckConstraint('version > 0', name='ck_ai_usage_policy_version'))
    op.execute("INSERT INTO public.ai_usage_policy_revisions (id, version, actor_account_id, configuration, created_at) "
               "SELECT '00000000-0000-0000-0000-000000000001'::uuid, 1, "
               "'00000000-0000-0000-0000-000000000000'::uuid, configuration, now() FROM public.ai_usage_policy")
    op.drop_table('ai_usage_policy')
