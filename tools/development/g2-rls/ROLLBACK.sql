\connect billing_payment_db
BEGIN;
SET LOCAL search_path=public;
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
                END $$;

DELETE FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261021210000_EnableTenantRowSecurity';
COMMIT;

\connect notification_db
BEGIN;
SET LOCAL search_path=public;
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
                END $$;

DELETE FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261021210000_EnableTenantRowSecurity';
COMMIT;

\connect insights_audit_db
BEGIN;
SET LOCAL search_path=public;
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
                END $$;

DELETE FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261021210000_EnableTenantRowSecurity';
COMMIT;

\connect iam_db
BEGIN;
SET LOCAL search_path=public;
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
                END $$;

DELETE FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261021210000_EnableTenantRowSecurity';
COMMIT;

\connect platform_tenant_db
BEGIN;
SET LOCAL search_path=public;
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
                END $$;

DELETE FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261021210000_EnableTenantRowSecurity';
COMMIT;
