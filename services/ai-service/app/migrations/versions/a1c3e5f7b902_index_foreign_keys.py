"""Index foreign-key columns that had no index (joins on them and deletes of the referenced rows scanned the table)."""
from alembic import op

revision = 'a1c3e5f7b902'
down_revision = 'f2a6c0d4e818'
branch_labels = None
depends_on = None

INDEXES = [
    ("ai_executions", "provider_id"), ("ai_executions", "model_id"),
    ("ai_context_embeddings", "model_id"), ("ai_match_unit_embeddings", "model_id"),
    ("ai_recommendation_explanations", "recommendation_run_id"), ("ai_recommendation_explanations", "recommendation_result_id"),
    ("ai_recommendation_results", "candidate_id"), ("ai_recommendation_results", "matched_unit_id"),
]


def upgrade():
    for table, column in INDEXES:
        op.execute(f'CREATE INDEX IF NOT EXISTS ix_{table}_{column} ON {table} ({column})')


def downgrade():
    for table, column in INDEXES:
        op.execute(f'DROP INDEX IF EXISTS ix_{table}_{column}')
