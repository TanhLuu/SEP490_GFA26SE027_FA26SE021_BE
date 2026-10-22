BEGIN;

-- Company public: baseline Shared, new tenants, row-security policy.

SET LOCAL search_path TO public;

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

-- Existing association 4e397744-db2c-488d-a270-ad33e23740b2

SET LOCAL search_path TO "t_4e397744db2c488da270ad33e23740b2", public;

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
VALUES ('20261022041417_AddMembershipReminderPolicy', '8.0.11');

UPDATE public.membership_tenant_schemas SET applied_migrations = (SELECT count(*) FROM "t_4e397744db2c488da270ad33e23740b2"."__EFMigrationsHistory"), updated_at = now() WHERE tenant_id = '4e397744-db2c-488d-a270-ad33e23740b2'::uuid AND schema_name = 't_4e397744db2c488da270ad33e23740b2' AND status = 'READY';

-- Existing association b4028978-5aa9-5815-b9ea-b247f4d583f3

SET LOCAL search_path TO "t_b40289785aa95815b9eab247f4d583f3", public;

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
VALUES ('20261022041417_AddMembershipReminderPolicy', '8.0.11');

UPDATE public.membership_tenant_schemas SET applied_migrations = (SELECT count(*) FROM "t_b40289785aa95815b9eab247f4d583f3"."__EFMigrationsHistory"), updated_at = now() WHERE tenant_id = 'b4028978-5aa9-5815-b9ea-b247f4d583f3'::uuid AND schema_name = 't_b40289785aa95815b9eab247f4d583f3' AND status = 'READY';

COMMIT;
