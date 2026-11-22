"""Keep optional product categories on matching posts; existing units remain uncategorized."""
from alembic import op
import sqlalchemy as sa

revision = 'a7c2e4f6b801'
down_revision = 'f6c8a1d3e205'
branch_labels = None
depends_on = None


def upgrade():
    op.add_column('ai_match_units', sa.Column('category_code', sa.String(50), nullable=True))
    op.add_column('ai_match_units', sa.Column('parent_category_code', sa.String(50), nullable=True))


def downgrade():
    op.drop_column('ai_match_units', 'parent_category_code')
    op.drop_column('ai_match_units', 'category_code')
