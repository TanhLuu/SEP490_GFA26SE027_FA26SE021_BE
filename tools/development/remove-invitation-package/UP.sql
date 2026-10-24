BEGIN;
DO $guard$ BEGIN
 IF current_database()<>'company_membership_db' THEN RAISE EXCEPTION 'Unexpected target database'; END IF;
 IF (SELECT max("MigrationId") FROM public."__EFMigrationsHistory") IS DISTINCT FROM '20261023133640_SimplifyMembershipPackageAllowances' THEN RAISE EXCEPTION 'Unexpected migration head'; END IF;
END $guard$;
SELECT pg_advisory_xact_lock(hashtextextended('remove-invitation-package',0));
DO $schemas$ DECLARE item record; BEGIN
 FOR item IN SELECT table_schema FROM information_schema.tables
  WHERE table_name='MembershipInvitation' AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$') ORDER BY table_schema LOOP
  EXECUTE replace('ALTER TABLE __TARGET__."MembershipInvitation" DROP CONSTRAINT IF EXISTS "FK_MembershipInvitation_MembershipPackage_proposed_package_id";
DROP INDEX IF EXISTS __TARGET__."IX_MembershipInvitation_proposed_package_id";
ALTER TABLE __TARGET__."MembershipInvitation" DROP COLUMN IF EXISTS proposed_package_id;','__TARGET__',quote_ident(item.table_schema));
  IF item.table_schema<>'public' THEN EXECUTE format('INSERT INTO %I."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES (%L,%L) ON CONFLICT DO NOTHING',item.table_schema,'20261024181010_RemoveInvitationPackage','8.0.11'); END IF;
 END LOOP;
 IF to_regclass('public.membership_tenant_schemas') IS NOT NULL THEN
  FOR item IN SELECT schema_name FROM public.membership_tenant_schemas WHERE status='READY' LOOP
   IF item.schema_name !~ '^t_[0-9a-f]{32}$' THEN RAISE EXCEPTION 'Invalid registered schema'; END IF;
   EXECUTE format('UPDATE public.membership_tenant_schemas SET applied_migrations=(SELECT count(*) FROM %I."__EFMigrationsHistory") WHERE schema_name=%L',item.schema_name,item.schema_name);
  END LOOP;
 END IF;
END $schemas$;
INSERT INTO public."__EFMigrationsHistory" ("MigrationId","ProductVersion") SELECT '20261024181000_RemoveInvitationPackage',"ProductVersion" FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261023133640_SimplifyMembershipPackageAllowances';
COMMIT;
