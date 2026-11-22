-- Transaction-local lock + second empty check close the preflight/restore race.
SELECT pg_advisory_xact_lock(721904801);
DO $guard$
BEGIN
  IF EXISTS (SELECT 1 FROM pg_namespace WHERE nspname='bizconnect_snapshot') OR
     EXISTS (SELECT 1 FROM pg_namespace WHERE nspname NOT IN ('public','information_schema') AND nspname !~ '^pg_') OR
     EXISTS (SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
       WHERE n.nspname='public' AND c.relkind IN ('r','p','S','v','m','f')) OR
     EXISTS (SELECT 1 FROM pg_proc p JOIN pg_namespace n ON n.oid=p.pronamespace WHERE n.nspname='public') OR
     EXISTS (SELECT 1 FROM pg_extension WHERE extname <> 'plpgsql') OR
     EXISTS (SELECT 1 FROM pg_type t JOIN pg_namespace n ON n.oid=t.typnamespace WHERE n.nspname='public' AND t.typtype IN ('e','d'))
  THEN RAISE EXCEPTION 'Refusing a nonempty unmarked database'; END IF;
END $guard$;
