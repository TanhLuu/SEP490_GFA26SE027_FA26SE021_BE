-- G2-6 REVIEW ONLY: no DROP DATABASE/TABLE, TRUNCATE or business-row modifications.
-- Five explicit databases; each transaction is independent.
-- Runtime role password rotation and user-secrets update occur without printing secrets.

\connect billing_payment_db
BEGIN;
SET LOCAL search_path=public;
-- Apply only inside the named database billing_payment_db; never reassign other service objects.
-- Runtime password rotation is separate: generated in memory, stored in user-secrets, never printed.
DO $$
DECLARE item record;
BEGIN
    IF current_database() <> 'billing_payment_db' THEN RAISE EXCEPTION 'Wrong service database'; END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'billing_payment_user') THEN
        CREATE ROLE billing_payment_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    END IF;
    ALTER ROLE billing_payment_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    GRANT CONNECT ON DATABASE billing_payment_db TO billing_payment_user;
    GRANT USAGE, CREATE ON SCHEMA public TO billing_payment_user;
    FOR item IN
        SELECT c.relname,c.relkind FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
        WHERE n.nspname='public' AND c.relkind IN ('r','p','S','v','m','f')
          AND pg_get_userbyid(c.relowner)='postgres'
          AND NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype='e')
          AND (c.relkind <> 'S' OR NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype IN ('a','i')))
    LOOP
        EXECUTE format('ALTER %s public.%I OWNER TO billing_payment_user',
            CASE item.relkind WHEN 'S' THEN 'SEQUENCE' WHEN 'v' THEN 'VIEW' WHEN 'm' THEN 'MATERIALIZED VIEW' WHEN 'f' THEN 'FOREIGN TABLE' ELSE 'TABLE' END,item.relname);
    END LOOP;
END $$;

                DO $$
                DECLARE
                    item record;
                    predicate text;
                BEGIN
                    -- Every base table of this schema with a tenant column. Association-scoped sessions (app.tenant_scope = 'tenant')
                    -- see and write only rows of app.tenant_id; service-wide sessions (workers, migrations, platform administration)
                    -- keep full access. Nullable tenant columns mark platform-wide rows, which stay readable.
                    FOR item IN
                        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
                        FROM information_schema.columns c
                        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
                          AND c.table_name <> 'community_tenant_schemas'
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

INSERT INTO public."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ('20261021210000_EnableTenantRowSecurity','8.0.11') ON CONFLICT DO NOTHING;
COMMIT;

\connect notification_db
BEGIN;
SET LOCAL search_path=public;
-- Apply only inside the named database notification_db; never reassign other service objects.
-- Runtime password rotation is separate: generated in memory, stored in user-secrets, never printed.
DO $$
DECLARE item record;
BEGIN
    IF current_database() <> 'notification_db' THEN RAISE EXCEPTION 'Wrong service database'; END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'notification_user') THEN
        CREATE ROLE notification_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    END IF;
    ALTER ROLE notification_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    GRANT CONNECT ON DATABASE notification_db TO notification_user;
    GRANT USAGE, CREATE ON SCHEMA public TO notification_user;
    FOR item IN
        SELECT c.relname,c.relkind FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
        WHERE n.nspname='public' AND c.relkind IN ('r','p','S','v','m','f')
          AND pg_get_userbyid(c.relowner)='postgres'
          AND NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype='e')
          AND (c.relkind <> 'S' OR NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype IN ('a','i')))
    LOOP
        EXECUTE format('ALTER %s public.%I OWNER TO notification_user',
            CASE item.relkind WHEN 'S' THEN 'SEQUENCE' WHEN 'v' THEN 'VIEW' WHEN 'm' THEN 'MATERIALIZED VIEW' WHEN 'f' THEN 'FOREIGN TABLE' ELSE 'TABLE' END,item.relname);
    END LOOP;
END $$;

                DO $$
                DECLARE
                    item record;
                    predicate text;
                BEGIN
                    -- Every base table of this schema with a tenant column. Association-scoped sessions (app.tenant_scope = 'tenant')
                    -- see and write only rows of app.tenant_id; service-wide sessions (workers, migrations, platform administration)
                    -- keep full access. Nullable tenant columns mark platform-wide rows, which stay readable.
                    FOR item IN
                        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
                        FROM information_schema.columns c
                        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
                          AND c.table_name <> 'community_tenant_schemas'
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

INSERT INTO public."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ('20261021210000_EnableTenantRowSecurity','8.0.11') ON CONFLICT DO NOTHING;
COMMIT;

\connect insights_audit_db
BEGIN;
SET LOCAL search_path=public;
-- Apply only inside the named database insights_audit_db; never reassign other service objects.
-- Runtime password rotation is separate: generated in memory, stored in user-secrets, never printed.
DO $$
DECLARE item record;
BEGIN
    IF current_database() <> 'insights_audit_db' THEN RAISE EXCEPTION 'Wrong service database'; END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'insights_audit_user') THEN
        CREATE ROLE insights_audit_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    END IF;
    ALTER ROLE insights_audit_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    GRANT CONNECT ON DATABASE insights_audit_db TO insights_audit_user;
    GRANT USAGE, CREATE ON SCHEMA public TO insights_audit_user;
    FOR item IN
        SELECT c.relname,c.relkind FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
        WHERE n.nspname='public' AND c.relkind IN ('r','p','S','v','m','f')
          AND pg_get_userbyid(c.relowner)='postgres'
          AND NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype='e')
          AND (c.relkind <> 'S' OR NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype IN ('a','i')))
    LOOP
        EXECUTE format('ALTER %s public.%I OWNER TO insights_audit_user',
            CASE item.relkind WHEN 'S' THEN 'SEQUENCE' WHEN 'v' THEN 'VIEW' WHEN 'm' THEN 'MATERIALIZED VIEW' WHEN 'f' THEN 'FOREIGN TABLE' ELSE 'TABLE' END,item.relname);
    END LOOP;
END $$;

                DO $$
                DECLARE
                    item record;
                    predicate text;
                BEGIN
                    -- Every base table of this schema with a tenant column. Association-scoped sessions (app.tenant_scope = 'tenant')
                    -- see and write only rows of app.tenant_id; service-wide sessions (workers, migrations, platform administration)
                    -- keep full access. Nullable tenant columns mark platform-wide rows, which stay readable.
                    FOR item IN
                        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
                        FROM information_schema.columns c
                        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
                          AND c.table_name <> 'community_tenant_schemas'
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

INSERT INTO public."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ('20261021210000_EnableTenantRowSecurity','8.0.11') ON CONFLICT DO NOTHING;
COMMIT;

\connect iam_db
BEGIN;
SET LOCAL search_path=public;
-- Apply only inside the named database iam_db; never reassign other service objects.
-- Runtime password rotation is separate: generated in memory, stored in user-secrets, never printed.
DO $$
DECLARE item record;
BEGIN
    IF current_database() <> 'iam_db' THEN RAISE EXCEPTION 'Wrong service database'; END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'iam_user') THEN
        CREATE ROLE iam_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    END IF;
    ALTER ROLE iam_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    GRANT CONNECT ON DATABASE iam_db TO iam_user;
    GRANT USAGE, CREATE ON SCHEMA public TO iam_user;
    FOR item IN
        SELECT c.relname,c.relkind FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
        WHERE n.nspname='public' AND c.relkind IN ('r','p','S','v','m','f')
          AND pg_get_userbyid(c.relowner)='postgres'
          AND NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype='e')
          AND (c.relkind <> 'S' OR NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype IN ('a','i')))
    LOOP
        EXECUTE format('ALTER %s public.%I OWNER TO iam_user',
            CASE item.relkind WHEN 'S' THEN 'SEQUENCE' WHEN 'v' THEN 'VIEW' WHEN 'm' THEN 'MATERIALIZED VIEW' WHEN 'f' THEN 'FOREIGN TABLE' ELSE 'TABLE' END,item.relname);
    END LOOP;
END $$;

                DO $$
                DECLARE
                    item record;
                    predicate text;
                BEGIN
                    -- Every base table of this schema with a tenant column. Association-scoped sessions (app.tenant_scope = 'tenant')
                    -- see and write only rows of app.tenant_id; service-wide sessions (workers, migrations, platform administration)
                    -- keep full access. Nullable tenant columns mark platform-wide rows, which stay readable.
                    FOR item IN
                        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
                        FROM information_schema.columns c
                        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
                          AND c.table_name <> 'community_tenant_schemas'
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

INSERT INTO public."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ('20261021210000_EnableTenantRowSecurity','8.0.11') ON CONFLICT DO NOTHING;
COMMIT;

\connect platform_tenant_db
BEGIN;
SET LOCAL search_path=public;
-- Apply only inside the named database platform_tenant_db; never reassign other service objects.
-- Runtime password rotation is separate: generated in memory, stored in user-secrets, never printed.
DO $$
DECLARE item record;
BEGIN
    IF current_database() <> 'platform_tenant_db' THEN RAISE EXCEPTION 'Wrong service database'; END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'platform_tenant_user') THEN
        CREATE ROLE platform_tenant_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    END IF;
    ALTER ROLE platform_tenant_user LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
    GRANT CONNECT ON DATABASE platform_tenant_db TO platform_tenant_user;
    GRANT USAGE, CREATE ON SCHEMA public TO platform_tenant_user;
    FOR item IN
        SELECT c.relname,c.relkind FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
        WHERE n.nspname='public' AND c.relkind IN ('r','p','S','v','m','f')
          AND pg_get_userbyid(c.relowner)='postgres'
          AND NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype='e')
          AND (c.relkind <> 'S' OR NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype IN ('a','i')))
    LOOP
        EXECUTE format('ALTER %s public.%I OWNER TO platform_tenant_user',
            CASE item.relkind WHEN 'S' THEN 'SEQUENCE' WHEN 'v' THEN 'VIEW' WHEN 'm' THEN 'MATERIALIZED VIEW' WHEN 'f' THEN 'FOREIGN TABLE' ELSE 'TABLE' END,item.relname);
    END LOOP;
END $$;

                DO $$
                DECLARE
                    item record;
                    predicate text;
                BEGIN
                    -- Every base table of this schema with a tenant column. Association-scoped sessions (app.tenant_scope = 'tenant')
                    -- see and write only rows of app.tenant_id; service-wide sessions (workers, migrations, platform administration)
                    -- keep full access. Nullable tenant columns mark platform-wide rows, which stay readable.
                    FOR item IN
                        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
                        FROM information_schema.columns c
                        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
                          AND c.table_name <> 'community_tenant_schemas'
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

INSERT INTO public."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ('20261021210000_EnableTenantRowSecurity','8.0.11') ON CONFLICT DO NOTHING;
COMMIT;
