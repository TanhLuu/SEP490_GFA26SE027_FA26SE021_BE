START TRANSACTION;

CREATE TABLE "MembershipReminderPolicy" (
    tenant_id uuid NOT NULL,
    days_before integer[] NOT NULL,
    updated_by_account_id uuid NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    version bigint NOT NULL,
    CONSTRAINT "PK_MembershipReminderPolicy" PRIMARY KEY (tenant_id),
    CONSTRAINT "CK_MembershipReminderPolicy_days" CHECK (cardinality(days_before) <= 6 AND 1 <= ALL(days_before) AND 60 >= ALL(days_before))
);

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
END $$;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261022041407_AddMembershipReminderPolicy', '8.0.11');

COMMIT;

