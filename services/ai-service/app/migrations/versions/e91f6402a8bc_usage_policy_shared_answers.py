"""Versioned SA policy, short-lived shared answers and execution measurement."""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql

revision = 'e91f6402a8bc'
down_revision = 'd8a1f203b467'
branch_labels = None
depends_on = None


def upgrade():
    op.create_table('ai_usage_policy_revisions', sa.Column('id', sa.Uuid(), primary_key=True),
        sa.Column('version', sa.Integer(), nullable=False, unique=True),
        sa.Column('actor_account_id', sa.Uuid(), nullable=False), sa.Column('restored_from', sa.Integer()),
        sa.Column('configuration', postgresql.JSONB(), nullable=False),
        sa.Column('created_at', sa.DateTime(timezone=True), nullable=False),
        sa.CheckConstraint('version > 0', name='ck_ai_usage_policy_version'))
    op.create_table('ai_shared_answers', sa.Column('key', sa.String(64), primary_key=True),
        sa.Column('tenant_id', sa.Uuid(), nullable=False), sa.Column('payload', postgresql.JSONB(), nullable=False),
        sa.Column('expires_at', sa.DateTime(timezone=True), nullable=False))
    op.create_index('ix_ai_shared_answers_tenant_id', 'ai_shared_answers', ['tenant_id'])
    op.create_index('ix_ai_shared_answers_expires_at', 'ai_shared_answers', ['expires_at'])
    for name, kind in [('resolution_kind', sa.String(16)), ('provider_attempts', sa.Integer()), ('policy_version', sa.Integer())]:
        op.add_column('ai_executions', sa.Column(name, kind, nullable=True))


def downgrade():
    for name in ['policy_version', 'provider_attempts', 'resolution_kind']:
        op.drop_column('ai_executions', name)
    op.drop_table('ai_shared_answers')
    op.drop_table('ai_usage_policy_revisions')
