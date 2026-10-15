"""Retire the association-operated opportunity recommendation branch."""
from alembic import op

revision = "d6f204b981a7"
down_revision = "c9a6e184d320"
branch_labels = None
depends_on = None


def upgrade():
    # Recommendations are derived data. Keep executions and token usage as history.
    op.execute("""
        DELETE FROM ai_recommendation_explanations
        WHERE recommendation_run_id IN (
            SELECT id FROM ai_recommendation_runs WHERE subject_type = 'OPPORTUNITY'
        )
    """)
    op.execute("""
        DELETE FROM ai_recommendation_results
        WHERE recommendation_run_id IN (
            SELECT id FROM ai_recommendation_runs WHERE subject_type = 'OPPORTUNITY'
        )
    """)
    op.execute("DELETE FROM ai_recommendation_runs WHERE subject_type = 'OPPORTUNITY'")
    op.drop_constraint("ck_ai_recommendation_runs_subject", "ai_recommendation_runs", type_="check")
    op.create_check_constraint("ck_ai_recommendation_runs_subject", "ai_recommendation_runs", "subject_type = 'NEED'")


def downgrade():
    op.drop_constraint("ck_ai_recommendation_runs_subject", "ai_recommendation_runs", type_="check")
    op.create_check_constraint("ck_ai_recommendation_runs_subject", "ai_recommendation_runs", "subject_type IN ('NEED', 'OPPORTUNITY')")
    # Deleted derived recommendations are recomputed, never fabricated.
