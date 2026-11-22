"""Administrator-managed provider credentials and pluggable adapter protocols.

Environment-variable secret references are retired: REMOTE providers that used
one keep their metadata but have no key until an administrator enters it."""
from alembic import op
import sqlalchemy as sa

revision = "b4d2c8e61a37"
down_revision = "f30b98e176a4"
branch_labels = None
depends_on = None


def upgrade():
    op.drop_constraint("ck_ai_providers_adapter_type", "ai_providers", type_="check")
    op.create_check_constraint("ck_ai_providers_adapter_type_format", "ai_providers",
                               "adapter_type ~ '^[A-Z0-9_]{1,32}$'")
    op.add_column("ai_providers", sa.Column("credential_ciphertext", sa.LargeBinary(), nullable=True))
    op.add_column("ai_providers", sa.Column("credential_key_version", sa.String(50), nullable=True))
    op.add_column("ai_providers", sa.Column("credential_updated_at", sa.DateTime(timezone=True), nullable=True))
    op.create_check_constraint("ck_ai_providers_credential_pair", "ai_providers",
                               "(credential_ciphertext IS NULL) = (credential_key_version IS NULL)")
    op.drop_column("ai_providers", "secret_reference")


def downgrade():
    op.add_column("ai_providers", sa.Column("secret_reference", sa.String(255), nullable=True))
    op.drop_constraint("ck_ai_providers_credential_pair", "ai_providers", type_="check")
    op.drop_column("ai_providers", "credential_updated_at")
    op.drop_column("ai_providers", "credential_key_version")
    op.drop_column("ai_providers", "credential_ciphertext")
    op.drop_constraint("ck_ai_providers_adapter_type_format", "ai_providers", type_="check")
    # Fails deliberately while non-OpenAI providers exist; remove them first.
    op.create_check_constraint("ck_ai_providers_adapter_type", "ai_providers", "adapter_type = 'OPENAI_COMPATIBLE'")
