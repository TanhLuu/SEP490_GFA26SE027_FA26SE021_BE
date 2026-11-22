"""Same optional product category columns as the public schema for association schemas."""
from alembic import op
import sqlalchemy as sa

revision = 'f0c3a8e2d915'
down_revision = 'b3d5f7a9c104'
branch_labels = None
depends_on = None


def upgrade():
    op.add_column('ai_match_units', sa.Column('category_code', sa.String(50), nullable=True))
    op.add_column('ai_match_units', sa.Column('parent_category_code', sa.String(50), nullable=True))


def downgrade():
    op.drop_column('ai_match_units', 'parent_category_code')
    op.drop_column('ai_match_units', 'category_code')
