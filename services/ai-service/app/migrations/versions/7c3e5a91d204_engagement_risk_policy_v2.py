"""Accept engagement-risk-v2 rows: caller-defined policy, so thresholds are not encoded in the table."""
from alembic import op
revision = "7c3e5a91d204"
down_revision = "a613cd8e9420"
branch_labels = None
depends_on = None

V1 = "(numeric_score >= 70 AND risk_level = 'LOW') OR (numeric_score >= 40 AND numeric_score < 70 AND risk_level = 'MEDIUM') OR (numeric_score < 40 AND risk_level = 'HIGH')"
STRUCTURED = "numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND membership_id IS NOT NULL AND risk_level IS NOT NULL"


def upgrade():
    op.drop_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses", type_="check")
    op.drop_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", type_="check")
    op.create_check_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses",
        "retrieved_chunk_count >= 1 OR (retrieved_chunk_count = 0 AND prompt_key IN ('engagement-risk-v1', 'engagement-risk-v2'))")
    op.create_check_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses",
        "(prompt_key NOT IN ('engagement-risk-v1', 'engagement-risk-v2') AND numeric_score IS NULL AND risk_level IS NULL AND membership_id IS NULL)"
        f" OR (prompt_key = 'engagement-risk-v1' AND {STRUCTURED} AND ({V1}))"
        f" OR (prompt_key = 'engagement-risk-v2' AND {STRUCTURED} AND risk_level IN ('LOW', 'MEDIUM', 'HIGH'))")


def downgrade():
    connection = op.get_bind()
    import sqlalchemy as sa
    if connection.scalar(sa.text("SELECT EXISTS (SELECT 1 FROM ai_engagement_analyses WHERE prompt_key = 'engagement-risk-v2')")):
        raise RuntimeError("engagement-risk-v2 history prevents lossy downgrade")
    op.drop_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses", type_="check")
    op.drop_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", type_="check")
    op.create_check_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses",
        "retrieved_chunk_count >= 1 OR (retrieved_chunk_count = 0 AND prompt_key = 'engagement-risk-v1')")
    op.create_check_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses",
        f"(prompt_key <> 'engagement-risk-v1' AND numeric_score IS NULL AND risk_level IS NULL AND membership_id IS NULL) OR (prompt_key = 'engagement-risk-v1' AND {STRUCTURED} AND ({V1}))")
