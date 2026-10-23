"""The association schema registry keeps only what the service reads: status, applied revision and failure code.

Downgrade restores the timestamps as of now."""
from alembic import op

revision = 'a9d3e5b7c214'
down_revision = 'f4a8c2d6e917'
branch_labels = None
depends_on = None


def upgrade():
    op.execute("ALTER TABLE public.ai_tenant_schemas DROP COLUMN created_at, DROP COLUMN updated_at")


def downgrade():
    op.execute("ALTER TABLE public.ai_tenant_schemas ADD COLUMN created_at timestamptz NOT NULL DEFAULT now(), "
               "ADD COLUMN updated_at timestamptz NOT NULL DEFAULT now()")
    op.execute("ALTER TABLE public.ai_tenant_schemas ALTER COLUMN created_at DROP DEFAULT, ALTER COLUMN updated_at DROP DEFAULT")
