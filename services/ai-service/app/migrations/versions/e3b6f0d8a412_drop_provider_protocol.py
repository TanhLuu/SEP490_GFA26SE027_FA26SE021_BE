"""Providers are self-hosted OpenAI-style servers; the per-provider protocol column is no longer needed.

Downgrade restores the column with its former default for every row."""
import sqlalchemy as sa
from alembic import op

revision = 'e3b6f0d8a412'
down_revision = 'd7e1a4c9b285'
branch_labels = None
depends_on = None


def upgrade():
    op.drop_constraint("ck_ai_providers_adapter_type_format", "ai_providers", type_="check")
    op.drop_column("ai_providers", "adapter_type")


def downgrade():
    op.add_column("ai_providers", sa.Column("adapter_type", sa.String(32), nullable=False,
                                            server_default=sa.text("'OPENAI_COMPATIBLE'")))
    op.create_check_constraint("ck_ai_providers_adapter_type_format", "ai_providers", "adapter_type ~ '^[A-Z0-9_]{1,32}$'")
