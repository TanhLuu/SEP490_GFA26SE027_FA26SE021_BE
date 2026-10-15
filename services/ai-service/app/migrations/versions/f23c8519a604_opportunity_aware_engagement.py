"""Store opportunity-aware activity scores while preserving historical analyses."""
from alembic import op
import sqlalchemy as sa

revision = "f23c8519a604"
down_revision = "e41a2c7b9506"
branch_labels = None
depends_on = None

OLD_CHUNKS = "retrieved_chunk_count >= 1 OR (retrieved_chunk_count = 0 AND prompt_key IN ('engagement-risk-v1', 'engagement-risk-v2'))"
NEW_CHUNKS = "retrieved_chunk_count >= 1 OR (retrieved_chunk_count = 0 AND prompt_key IN ('engagement-risk-v1', 'engagement-risk-v2', 'engagement-risk-v3'))"
OLD_RISK = "(prompt_key NOT IN ('engagement-risk-v1', 'engagement-risk-v2') AND numeric_score IS NULL AND risk_level IS NULL AND membership_id IS NULL) OR (prompt_key = 'engagement-risk-v1' AND numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND membership_id IS NOT NULL AND risk_level IS NOT NULL AND ((numeric_score >= 70 AND risk_level = 'LOW') OR (numeric_score >= 40 AND numeric_score < 70 AND risk_level = 'MEDIUM') OR (numeric_score < 40 AND risk_level = 'HIGH'))) OR (prompt_key = 'engagement-risk-v2' AND numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND membership_id IS NOT NULL AND risk_level IS NOT NULL AND risk_level IN ('LOW', 'MEDIUM', 'HIGH'))"
NEW_RISK = "(prompt_key NOT IN ('engagement-risk-v1', 'engagement-risk-v2', 'engagement-risk-v3') AND numeric_score IS NULL AND risk_level IS NULL AND membership_id IS NULL) OR (prompt_key = 'engagement-risk-v1' AND numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND membership_id IS NOT NULL AND risk_level IS NOT NULL AND ((numeric_score >= 70 AND risk_level = 'LOW') OR (numeric_score >= 40 AND numeric_score < 70 AND risk_level = 'MEDIUM') OR (numeric_score < 40 AND risk_level = 'HIGH'))) OR (prompt_key = 'engagement-risk-v2' AND numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND membership_id IS NOT NULL AND risk_level IS NOT NULL AND risk_level IN ('LOW', 'MEDIUM', 'HIGH')) OR (prompt_key = 'engagement-risk-v3' AND risk_level IS NOT NULL AND membership_id IS NOT NULL AND available_points IS NOT NULL AND available_points >= 0 AND ((numeric_score IS NULL AND risk_level = 'UNKNOWN') OR (numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND risk_level IN ('LOW', 'MEDIUM', 'HIGH'))))"


def upgrade():
    op.add_column("ai_engagement_analyses", sa.Column("available_points", sa.Numeric(12, 2), nullable=True))
    op.drop_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", type_="check")
    op.drop_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses", type_="check")
    op.create_check_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", NEW_CHUNKS)
    op.create_check_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses", NEW_RISK)


def downgrade():
    op.execute("""DO $$ BEGIN
        IF EXISTS (SELECT 1 FROM ai_engagement_analyses WHERE prompt_key = 'engagement-risk-v3') THEN
            RAISE EXCEPTION 'Activity analysis history must be retained; downgrade is unsafe';
        END IF;
    END $$;""")
    op.drop_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", type_="check")
    op.drop_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses", type_="check")
    op.create_check_constraint("ck_ai_engagement_analyses_chunks", "ai_engagement_analyses", OLD_CHUNKS)
    op.create_check_constraint("ck_ai_engagement_analyses_risk", "ai_engagement_analyses", OLD_RISK)
    op.drop_column("ai_engagement_analyses", "available_points")
