"""Match units: short searchable parts of candidate projections, with reusable vectors.

Every active candidate gets one PROFILE unit from its current profile, so ranking works before B2B resends
profiles in the post-sectioned format (a new profile version then brings one unit per business post).
"""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql
from app.models.context import ContextVectorType

revision = "b6e3f0a1c254"
down_revision = "7c84d2a109ef"
branch_labels = None
depends_on = None


def upgrade():
    op.execute("CREATE EXTENSION IF NOT EXISTS vector")
    op.create_table("ai_match_units",
        sa.Column("id", sa.Uuid(), nullable=False),
        sa.Column("candidate_id", sa.Uuid(), nullable=False),
        sa.Column("unit_index", sa.Integer(), nullable=False),
        sa.Column("kind", sa.String(16), nullable=False),
        sa.Column("direction", sa.String(8), nullable=True),
        sa.Column("external_post_id", sa.String(128), nullable=True),
        sa.Column("content", sa.Text(), nullable=False),
        sa.Column("content_sha256", sa.CHAR(64), nullable=False),
        sa.Column("search_vector", postgresql.TSVECTOR(),
                  sa.Computed("to_tsvector('simple'::regconfig, content)", persisted=True), nullable=False),
        sa.PrimaryKeyConstraint("id"),
        sa.ForeignKeyConstraint(["candidate_id"], ["ai_match_candidates.id"], ondelete="CASCADE"),
        sa.UniqueConstraint("candidate_id", "unit_index", name="uq_ai_match_units_position"),
        sa.CheckConstraint("unit_index >= 0", name="ck_ai_match_units_index"),
        sa.CheckConstraint("kind IN ('PROFILE', 'POST')", name="ck_ai_match_units_kind"),
        sa.CheckConstraint("(kind = 'PROFILE' AND direction IS NULL) OR (kind = 'POST' AND direction IN ('BUY', 'SELL'))",
                           name="ck_ai_match_units_direction"),
        sa.CheckConstraint("content ~ '[^[:space:]]' AND char_length(content) <= 4000", name="ck_ai_match_units_content"),
        sa.CheckConstraint("content_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_match_units_hash"))
    op.create_index("ix_ai_match_units_candidate_id", "ai_match_units", ["candidate_id"])
    op.create_index("ix_ai_match_units_search_vector", "ai_match_units", ["search_vector"], postgresql_using="gin")
    op.create_table("ai_match_unit_embeddings",
        sa.Column("unit_id", sa.Uuid(), nullable=False),
        sa.Column("model_id", sa.Uuid(), nullable=False),
        sa.Column("model_identity", sa.CHAR(64), nullable=False),
        sa.Column("embedding", ContextVectorType(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False),
        sa.PrimaryKeyConstraint("unit_id", "model_id", "model_identity"),
        sa.ForeignKeyConstraint(["unit_id"], ["ai_match_units.id"], ondelete="CASCADE"),
        sa.ForeignKeyConstraint(["model_id"], ["ai_models.id"], ondelete="RESTRICT"),
        sa.CheckConstraint("vector_dims(embedding) > 0", name="ck_ai_match_unit_embeddings_dimension"))
    op.execute("""
        INSERT INTO ai_match_units (id, candidate_id, unit_index, kind, content, content_sha256)
        SELECT gen_random_uuid(), id, 0, 'PROFILE', left(profile_text, 4000),
               encode(sha256(convert_to(left(profile_text, 4000), 'UTF8')), 'hex')
        FROM ai_match_candidates
        WHERE is_active AND left(profile_text, 4000) ~ '[^[:space:]]'
    """)


def downgrade():
    op.drop_table("ai_match_unit_embeddings")
    op.drop_index("ix_ai_match_units_search_vector", table_name="ai_match_units")
    op.drop_index("ix_ai_match_units_candidate_id", table_name="ai_match_units")
    op.drop_table("ai_match_units")
