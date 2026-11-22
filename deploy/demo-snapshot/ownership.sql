-- Run as the restore superuser after COPY, still inside the restore transaction.
-- FORCE RLS remains enabled; service roles must own objects for future migrations.
-- Never REASSIGN OWNED BY postgres (that affects shared database ownership too).
SELECT set_config('bizconnect.restore_owner', :'service_owner', true);
DO $ownership$
DECLARE r record; target text := current_setting('bizconnect.restore_owner');
BEGIN
  FOR r IN SELECT n.oid,n.nspname FROM pg_namespace n
    WHERE n.nspname NOT IN ('information_schema','bizconnect_snapshot') AND n.nspname !~ '^pg_'
    AND NOT EXISTS(SELECT 1 FROM pg_depend d WHERE d.classid='pg_namespace'::regclass AND d.objid=n.oid AND d.deptype='e')
  LOOP
    EXECUTE format('ALTER SCHEMA %I OWNER TO %I',r.nspname,target);
    EXECUTE format('GRANT USAGE, CREATE ON SCHEMA %I TO %I',r.nspname,target);
  END LOOP;
  FOR r IN SELECT n.nspname,c.relname,c.relkind FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
    WHERE n.nspname NOT IN ('information_schema','bizconnect_snapshot') AND n.nspname !~ '^pg_'
    AND c.relkind IN ('r','p','S','v','m','f')
    AND NOT EXISTS(SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype='e')
    ORDER BY c.relkind='S'
  LOOP
    EXECUTE format('ALTER %s %I.%I OWNER TO %I',CASE r.relkind WHEN 'S' THEN 'SEQUENCE' WHEN 'v' THEN 'VIEW'
      WHEN 'm' THEN 'MATERIALIZED VIEW' WHEN 'f' THEN 'FOREIGN TABLE' ELSE 'TABLE' END,r.nspname,r.relname,target);
  END LOOP;
  FOR r IN SELECT p.oid,p.prokind FROM pg_proc p JOIN pg_namespace n ON n.oid=p.pronamespace
    WHERE n.nspname NOT IN ('information_schema','bizconnect_snapshot') AND n.nspname !~ '^pg_'
    AND NOT EXISTS(SELECT 1 FROM pg_depend d WHERE d.classid='pg_proc'::regclass AND d.objid=p.oid AND d.deptype='e')
  LOOP
    EXECUTE format('ALTER %s %s OWNER TO %I',CASE r.prokind WHEN 'p' THEN 'PROCEDURE' WHEN 'a' THEN 'AGGREGATE' ELSE 'FUNCTION' END,r.oid::regprocedure,target);
  END LOOP;
  FOR r IN SELECT n.nspname,t.typname FROM pg_type t JOIN pg_namespace n ON n.oid=t.typnamespace
    WHERE n.nspname NOT IN ('information_schema','bizconnect_snapshot') AND n.nspname !~ '^pg_'
    AND t.typtype IN ('e','d')
    AND NOT EXISTS(SELECT 1 FROM pg_depend d WHERE d.classid='pg_type'::regclass AND d.objid=t.oid AND d.deptype='e')
  LOOP
    EXECUTE format('ALTER TYPE %I.%I OWNER TO %I',r.nspname,r.typname,target);
  END LOOP;
END $ownership$;
