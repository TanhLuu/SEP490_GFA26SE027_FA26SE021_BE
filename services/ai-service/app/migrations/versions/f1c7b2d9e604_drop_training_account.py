"""Who trained a classifier is recorded in the platform activity log; the copy kept here was never read.

Downgrade restores the empty column."""
from alembic import op

revision = 'f1c7b2d9e604'
down_revision = 'da1291c4bf82'
branch_labels = None
depends_on = None


def upgrade():
    op.execute("ALTER TABLE public.ai_engagement_models DROP COLUMN created_by_account_id")


def downgrade():
    op.execute("ALTER TABLE public.ai_engagement_models ADD COLUMN created_by_account_id uuid")
