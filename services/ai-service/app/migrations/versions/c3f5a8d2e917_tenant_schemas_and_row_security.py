"""Registry of association schemas and row-level security on every table with a tenant column.

No data changes. Association-scoped sessions (app.tenant_scope = 'tenant') see and write only their association's rows;
service-wide sessions (workers, migrations, platform administration) keep full access. Downgrade removes both."""
from alembic import op

revision = 'c3f5a8d2e917'
down_revision = 'b4d9e2a71c36'
branch_labels = None
depends_on = None

REGISTRY = """
CREATE TABLE IF NOT EXISTS public.ai_tenant_schemas (
    tenant_id uuid PRIMARY KEY,
    schema_name varchar(34) NOT NULL UNIQUE,
    status varchar(20) NOT NULL,
    applied_revision varchar(32),
    failure_code varchar(64),
    created_at timestamptz NOT NULL,
    updated_at timestamptz NOT NULL,
    CONSTRAINT ck_ai_tenant_schema_name CHECK (schema_name = 't_' || replace(tenant_id::text, '-', '')),
    CONSTRAINT ck_ai_tenant_schema_status CHECK (status IN ('PROVISIONING', 'READY', 'FAILED'))
)
"""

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
          AND c.table_name <> 'ai_tenant_schemas'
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

NO_ROW_SECURITY = """
DO $$
DECLARE item record;
BEGIN
    FOR item IN
        SELECT tablename FROM pg_policies WHERE schemaname = current_schema() AND policyname = 'bizconnect_tenant_isolation'
    LOOP
        EXECUTE format('DROP POLICY IF EXISTS bizconnect_tenant_isolation ON %I', item.tablename);
        EXECUTE format('ALTER TABLE %I NO FORCE ROW LEVEL SECURITY', item.tablename);
        EXECUTE format('ALTER TABLE %I DISABLE ROW LEVEL SECURITY', item.tablename);
    END LOOP;
END $$
"""


def upgrade():
    op.execute(REGISTRY)
    op.execute(ROW_SECURITY)


def downgrade():
    op.execute(NO_ROW_SECURITY)
    op.execute("DROP TABLE IF EXISTS public.ai_tenant_schemas")
