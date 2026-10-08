"""Persist structured engagement results; preserve legacy labels without fabricated backfill."""
from alembic import op
import sqlalchemy as sa
revision = "d1e49ad67302"
down_revision = "c83a420f1901"
branch_labels = None
depends_on = None


def upgrade():
    op.add_column("ai_engagement_analyses", sa.Column("membership_id", sa.Uuid(), nullable=True))
    op.add_column("ai_engagement_analyses", sa.Column("numeric_score", sa.Numeric(10, 4), nullable=True))
    op.add_column("ai_engagement_analyses", sa.Column("risk_level", sa.String(16), nullable=True))
    op.drop_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", type_="check")
    op.create_check_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", "retrieved_chunk_count >= 1 OR (retrieved_chunk_count = 0 AND prompt_key = 'engagement-risk-v1')")
    op.create_check_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses", "(prompt_key <> 'engagement-risk-v1' AND numeric_score IS NULL AND risk_level IS NULL AND membership_id IS NULL) OR (prompt_key = 'engagement-risk-v1' AND numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND membership_id IS NOT NULL AND risk_level IS NOT NULL AND ((numeric_score >= 70 AND risk_level = 'LOW') OR (numeric_score >= 40 AND numeric_score < 70 AND risk_level = 'MEDIUM') OR (numeric_score < 40 AND risk_level = 'HIGH')))")


def downgrade():
    # Preserve historic analyses; refuse lossy downgrade while structured results exist.
    connection = op.get_bind()
    if connection.scalar(sa.text("SELECT EXISTS (SELECT 1 FROM ai_engagement_analyses WHERE prompt_key = 'engagement-risk-v1')")):
        raise RuntimeError("Structured engagement history prevents lossy downgrade")
    op.drop_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses", type_="check")
    op.drop_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", type_="check")
    op.create_check_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", "retrieved_chunk_count >= 1")
    for column in ("risk_level", "numeric_score", "membership_id"):
        op.drop_column("ai_engagement_analyses", column)
