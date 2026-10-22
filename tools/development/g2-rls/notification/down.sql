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
