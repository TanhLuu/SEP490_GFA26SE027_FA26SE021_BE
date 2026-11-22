"""Durable, idempotent SA cache reset audit; no existing data changed."""
from alembic import op
import sqlalchemy as sa

revision = 'a21e7d640b98'
down_revision = 'f0b2c154e983'
branch_labels = None
depends_on = None


def upgrade():
    op.create_table('ai_cache_resets', sa.Column('id', sa.Uuid(), nullable=False),
        sa.Column('tenant_id', sa.Uuid(), nullable=True),
        sa.Column('actor_account_id', sa.Uuid(), nullable=False),
        sa.Column('created_at', sa.DateTime(timezone=True), nullable=False),
        sa.PrimaryKeyConstraint('id', name='pk_ai_cache_resets'))


def downgrade():
    op.drop_table('ai_cache_resets')
