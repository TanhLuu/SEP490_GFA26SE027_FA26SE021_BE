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
