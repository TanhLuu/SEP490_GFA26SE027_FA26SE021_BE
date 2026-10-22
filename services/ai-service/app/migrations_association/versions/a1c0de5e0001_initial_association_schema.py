"""Association schema of ai-service: its 17 association tables, as they are in public at revision b4d9e2a71c36.

Platform tables (providers, models, usage policy, entitlements, reset audits) stay in public and are referenced
there. A change to an association table needs a revision in both chains (app/migrations and this one)."""
import json
from pathlib import Path

from alembic import op

revision = 'a1c0de5e0001'
down_revision = None
branch_labels = None
depends_on = None

TABLES = ["ai_context_sources", "ai_context_documents", "ai_context_chunks", "ai_context_embeddings", "ai_conversations",
          "ai_conversation_messages", "ai_engagement_analyses", "ai_executions", "ai_match_candidates", "ai_match_units",
          "ai_match_unit_embeddings", "ai_recommendation_runs", "ai_recommendation_results", "ai_recommendation_explanations",
          "ai_shared_answers", "ai_token_budget_reservations", "ai_token_usage_periods"]

ROW_SECURITY = """
DO $$
DECLARE
    item record;
    predicate text;
BEGIN
    FOR item IN
        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
        FROM information_schema.columns c
        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
        ORDER BY c.table_name
    LOOP
        predicate := format($f$coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR %I = nullif(current_setting('app.tenant_id', true), '')::uuid$f$, item.column_name)
            || CASE WHEN item.nullable THEN format($f$ OR %I IS NULL$f$, item.column_name) ELSE '' END;
        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', item.table_name);
        EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY', item.table_name);
        EXECUTE format('DROP POLICY IF EXISTS bizconnect_tenant_isolation ON %I', item.table_name);
        EXECUTE format('CREATE POLICY bizconnect_tenant_isolation ON %I USING (%s) WITH CHECK (%s)', item.table_name, predicate, predicate);
    END LOOP;
END $$
"""


def upgrade():
    # One statement per call: asyncpg runs prepared statements, which hold a single command.
    for statement in json.loads(Path(__file__).resolve().parents[1].joinpath("initial_association_schema.json").read_text(encoding="utf-8")):
        op.execute(statement)
    op.execute(ROW_SECURITY)


def downgrade():
    # Undoing this revision would delete the association's data. Retiring a schema is a deliberate, approved
    # operation on its own, never a side effect of a downgrade.
    raise RuntimeError("The initial association schema is not downgraded; retire the schema deliberately instead.")
