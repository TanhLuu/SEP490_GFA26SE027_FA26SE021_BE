"""Versioned engagement result cache; retain all historical analyses."""
from alembic import op
import sqlalchemy as sa

revision = "d76c2e9f4108"
down_revision = "f23c8519a604"
branch_labels = None
depends_on = None


def upgrade():
    op.add_column("ai_engagement_analyses", sa.Column("request_fingerprint", sa.CHAR(64), nullable=True))
    op.add_column("ai_engagement_analyses", sa.Column("cache_fingerprint", sa.CHAR(64), nullable=True))
    op.add_column("ai_engagement_analyses", sa.Column("cache_expires_at", sa.DateTime(timezone=True), nullable=True))
    op.create_check_constraint("ck_ai_engagement_analyses_request_hash", "ai_engagement_analyses",
        "request_fingerprint IS NULL OR request_fingerprint ~ '^[0-9a-f]{64}$'")
    op.create_check_constraint("ck_ai_engagement_analyses_cache", "ai_engagement_analyses",
        "(cache_fingerprint IS NULL AND cache_expires_at IS NULL) OR (cache_fingerprint IS NOT NULL AND cache_fingerprint ~ '^[0-9a-f]{64}$' AND cache_expires_at IS NOT NULL)")
    op.create_index("ix_ai_engagement_analyses_cache", "ai_engagement_analyses",
        ["tenant_id", "subject_type", "external_subject_id", "cache_fingerprint", "cache_expires_at"],
        postgresql_where=sa.text("cache_fingerprint IS NOT NULL"))


def downgrade():
    op.drop_index("ix_ai_engagement_analyses_cache", table_name="ai_engagement_analyses")
    op.drop_constraint("ck_ai_engagement_analyses_cache", "ai_engagement_analyses", type_="check")
    op.drop_constraint("ck_ai_engagement_analyses_request_hash", "ai_engagement_analyses", type_="check")
    op.drop_column("ai_engagement_analyses", "cache_expires_at")
    op.drop_column("ai_engagement_analyses", "cache_fingerprint")
    op.drop_column("ai_engagement_analyses", "request_fingerprint")
