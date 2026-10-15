"""Allow explicitly labelled semantic scores; no table or column changes."""
from alembic import op
revision = "a613cd8e9420"
down_revision = "b4d2c8e61a37"
branch_labels = None
depends_on = None

def upgrade():
    op.drop_constraint("ck_ai_recommendation_results_kind", "ai_recommendation_results", type_="check")
    op.drop_constraint("ck_ai_recommendation_results_reason", "ai_recommendation_results", type_="check")
    op.create_check_constraint("ck_ai_recommendation_results_kind", "ai_recommendation_results", "score_kind IN ('LEXICAL_FTS', 'EMBEDDING_COSINE')")
    op.create_check_constraint("ck_ai_recommendation_results_reason", "ai_recommendation_results", "reason_code IN ('LEXICAL_MATCH', 'SEMANTIC_MATCH')")

def downgrade():
    # Refuse downgrade while semantic runs exist; never relabel or delete real history.
    op.drop_constraint("ck_ai_recommendation_results_kind", "ai_recommendation_results", type_="check")
    op.drop_constraint("ck_ai_recommendation_results_reason", "ai_recommendation_results", type_="check")
    op.create_check_constraint("ck_ai_recommendation_results_kind", "ai_recommendation_results", "score_kind = 'LEXICAL_FTS'")
    op.create_check_constraint("ck_ai_recommendation_results_reason", "ai_recommendation_results", "reason_code = 'LEXICAL_MATCH'")
