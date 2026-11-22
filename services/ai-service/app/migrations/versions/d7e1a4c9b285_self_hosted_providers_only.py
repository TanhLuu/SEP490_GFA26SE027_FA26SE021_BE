"""Self-hosted model servers only: providers keep a base URL and protocol, nothing else.

Removes providers that are not OPENAI_COMPATIBLE self-hosted servers (with their unused models), then the
provider kind and stored access-key columns. Fails instead of deleting anything that has execution history.
Downgrade restores the columns empty; removed providers are not restored."""
import sqlalchemy as sa
from alembic import op

revision = 'd7e1a4c9b285'
down_revision = 'c3f5a8d2e917'
branch_labels = None
depends_on = None

OBSOLETE = "SELECT id FROM public.ai_providers WHERE provider_kind <> 'LOCAL' OR adapter_type <> 'OPENAI_COMPATIBLE'"


def upgrade():
    op.execute(f"DELETE FROM public.ai_models WHERE provider_id IN ({OBSOLETE})")
    op.execute(f"DELETE FROM public.ai_providers WHERE id IN ({OBSOLETE})")
    op.drop_constraint("ck_ai_providers_credential_pair", "ai_providers", type_="check")
    op.drop_constraint("ck_ai_providers_kind", "ai_providers", type_="check")
    op.drop_column("ai_providers", "credential_updated_at")
    op.drop_column("ai_providers", "credential_key_version")
    op.drop_column("ai_providers", "credential_ciphertext")
    op.drop_column("ai_providers", "provider_kind")


def downgrade():
    op.add_column("ai_providers", sa.Column("provider_kind", sa.String(16), nullable=False, server_default="LOCAL"))
    op.alter_column("ai_providers", "provider_kind", server_default=None)
    op.add_column("ai_providers", sa.Column("credential_ciphertext", sa.LargeBinary(), nullable=True))
    op.add_column("ai_providers", sa.Column("credential_key_version", sa.String(50), nullable=True))
    op.add_column("ai_providers", sa.Column("credential_updated_at", sa.DateTime(timezone=True), nullable=True))
    op.create_check_constraint("ck_ai_providers_kind", "ai_providers", "provider_kind IN ('REMOTE', 'LOCAL')")
    op.create_check_constraint("ck_ai_providers_credential_pair", "ai_providers",
                               "(credential_ciphertext IS NULL) = (credential_key_version IS NULL)")
