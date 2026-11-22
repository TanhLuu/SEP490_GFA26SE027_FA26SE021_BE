namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
/// <summary>Retires the optional package suggestion without changing invitation decisions or memberships.</summary>
public static class InvitationPackageSchemaMigration
{
    public const string UpgradeAll = """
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
""";
    public const string DowngradeAll = """
SELECT pg_advisory_xact_lock(hashtextextended('remove-invitation-package',0));
DO $schemas$ DECLARE item record; BEGIN
 FOR item IN SELECT table_schema FROM information_schema.tables
  WHERE table_name='MembershipInvitation' AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$') ORDER BY table_schema LOOP
  EXECUTE replace('-- Schema rollback only: removed suggestions are not reconstructed.
ALTER TABLE __TARGET__."MembershipInvitation" ADD COLUMN IF NOT EXISTS proposed_package_id uuid NULL;
DO $fk$ BEGIN
 IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid=''__TARGET__."MembershipInvitation"''::regclass AND conname=''FK_MembershipInvitation_MembershipPackage_proposed_package_id'') THEN
  ALTER TABLE __TARGET__."MembershipInvitation" ADD CONSTRAINT "FK_MembershipInvitation_MembershipPackage_proposed_package_id" FOREIGN KEY (proposed_package_id) REFERENCES __TARGET__."MembershipPackage"(package_id) ON DELETE RESTRICT;
 END IF;
END $fk$;
CREATE INDEX IF NOT EXISTS "IX_MembershipInvitation_proposed_package_id" ON __TARGET__."MembershipInvitation"(proposed_package_id);','__TARGET__',quote_ident(item.table_schema));
  IF item.table_schema<>'public' THEN EXECUTE format('DELETE FROM %I."__EFMigrationsHistory" WHERE "MigrationId"=%L',item.table_schema,'20261024181010_RemoveInvitationPackage'); END IF;
 END LOOP;
 IF to_regclass('public.membership_tenant_schemas') IS NOT NULL THEN
  FOR item IN SELECT schema_name FROM public.membership_tenant_schemas WHERE status='READY' LOOP
   IF item.schema_name !~ '^t_[0-9a-f]{32}$' THEN RAISE EXCEPTION 'Invalid registered schema'; END IF;
   EXECUTE format('UPDATE public.membership_tenant_schemas SET applied_migrations=(SELECT count(*) FROM %I."__EFMigrationsHistory") WHERE schema_name=%L',item.schema_name,item.schema_name);
  END LOOP;
 END IF;
END $schemas$;
""";
    public const string UpgradeCurrent = """
DO $schema$ BEGIN
 IF current_schema()<>'public' AND current_schema() !~ '^t_[0-9a-f]{32}$' THEN RAISE EXCEPTION 'Invalid Company schema'; END IF;
 EXECUTE replace('ALTER TABLE __TARGET__."MembershipInvitation" DROP CONSTRAINT IF EXISTS "FK_MembershipInvitation_MembershipPackage_proposed_package_id";
DROP INDEX IF EXISTS __TARGET__."IX_MembershipInvitation_proposed_package_id";
ALTER TABLE __TARGET__."MembershipInvitation" DROP COLUMN IF EXISTS proposed_package_id;', '__TARGET__',quote_ident(current_schema()));
END $schema$;
""";
    public const string DowngradeCurrent = """
DO $schema$ BEGIN
 IF current_schema()<>'public' AND current_schema() !~ '^t_[0-9a-f]{32}$' THEN RAISE EXCEPTION 'Invalid Company schema'; END IF;
 EXECUTE replace('-- Schema rollback only: removed suggestions are not reconstructed.
ALTER TABLE __TARGET__."MembershipInvitation" ADD COLUMN IF NOT EXISTS proposed_package_id uuid NULL;
DO $fk$ BEGIN
 IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid=''__TARGET__."MembershipInvitation"''::regclass AND conname=''FK_MembershipInvitation_MembershipPackage_proposed_package_id'') THEN
  ALTER TABLE __TARGET__."MembershipInvitation" ADD CONSTRAINT "FK_MembershipInvitation_MembershipPackage_proposed_package_id" FOREIGN KEY (proposed_package_id) REFERENCES __TARGET__."MembershipPackage"(package_id) ON DELETE RESTRICT;
 END IF;
END $fk$;
CREATE INDEX IF NOT EXISTS "IX_MembershipInvitation_proposed_package_id" ON __TARGET__."MembershipInvitation"(proposed_package_id);', '__TARGET__',quote_ident(current_schema()));
END $schema$;
""";
}
