"""Audited and idempotent administrator resets of current token counters."""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql

revision = 'd8a1f203b467'
down_revision = 'c7f4a8b2d159'
branch_labels = None
depends_on = None


def upgrade():
    op.create_table('ai_token_budget_resets',
        sa.Column('id', sa.Uuid(), nullable=False),
        sa.Column('actor_account_id', sa.Uuid(), nullable=False),
        sa.Column('tenant_id', sa.Uuid(), nullable=True),
        sa.Column('period_kind', sa.String(8), nullable=False),
        sa.Column('affected_tenants', sa.Integer(), nullable=False),
        sa.Column('cleared_tokens', sa.BigInteger(), nullable=False),
        sa.Column('details', postgresql.JSONB(), nullable=False),
        sa.Column('created_at', sa.DateTime(timezone=True), nullable=False),
        sa.PrimaryKeyConstraint('id', name='pk_ai_token_budget_resets'),
        sa.CheckConstraint("period_kind IN ('DAILY','MONTHLY','BOTH')", name='ck_ai_token_budget_resets_kind'),
        sa.CheckConstraint('affected_tenants >= 0 AND cleared_tokens >= 0', name='ck_ai_token_budget_resets_counts'))


def downgrade():
    op.drop_table('ai_token_budget_resets')
