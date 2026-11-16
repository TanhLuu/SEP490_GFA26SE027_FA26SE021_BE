using System.Text.RegularExpressions;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Rules;
using MediatR;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
/// <summary>Preserves ledger rows and purchased limits; catalogue removal is deliberately last.</summary>
public static class MembershipAllowanceSchemaMigration
{
    public const string AssociationMigration = "20261023133650_SimplifyMembershipPackageAllowances";
    private static readonly (string Old, string New)[] Constraints = [("PK_MembershipBenefitUsage", "PK_MembershipAllowanceUsage"), ("FK_MembershipBenefitUsage_MembershipBenefitUsage_releases_usag~", "FK_MembershipAllowanceUsage_MembershipAllowanceUsage_releases_~"), ("FK_MembershipBenefitUsage_MembershipPackageSubscription_subscr~", "FK_MembershipAllowanceUsage_MembershipPackageSubscription_subs~"), ("FK_MembershipBenefitUsage_Membership_membership_id", "FK_MembershipAllowanceUsage_Membership_membership_id")];
    private static readonly (string Old, string New)[] Indexes = [("IX_MembershipBenefitUsage_idempotency_key", "IX_MembershipAllowanceUsage_idempotency_key"), ("IX_MembershipBenefitUsage_membership_id_benefit_code_period_st~", "IX_MembershipAllowanceUsage_membership_id_benefit_code_period_~"), ("IX_MembershipBenefitUsage_operation_key_created_at", "IX_MembershipAllowanceUsage_operation_key_created_at"), ("IX_MembershipBenefitUsage_releases_usage_id", "IX_MembershipAllowanceUsage_releases_usage_id"), ("IX_MembershipBenefitUsage_subscription_id", "IX_MembershipAllowanceUsage_subscription_id")];
    private static string Quote(string schema) => schema == "public" || Regex.IsMatch(schema, "^t_[0-9a-f]{32}$") ? "\"" + schema + "\"" : throw new ArgumentException("Invalid Company schema.");
    private static readonly (string Code, string Column)[] Limits = [("AI_ASSISTANT_QUESTION", "ai_questions_per_month"), ("B2B_CONNECTION_REQUEST", "connection_requests_per_month"), ("B2B_MEETING_REQUEST", "meeting_requests_per_month"), ("B2B_ACTIVE_BUSINESS_NEED", "max_open_business_needs")];
    public static string UpgradeSchema(string schema)
    {
        var q = Quote(schema);
        var sql = $$"""
            DO $guard$ BEGIN
              IF EXISTS (SELECT 1 FROM {{q}}."MembershipPackageVersionBenefit"
                WHERE benefit_code NOT IN ('AI_ASSISTANT_QUESTION','B2B_CONNECTION_REQUEST','B2B_MEETING_REQUEST','B2B_ACTIVE_BUSINESS_NEED')
                OR (benefit_code='B2B_ACTIVE_BUSINESS_NEED' AND (measure_kind<>'CONCURRENT' OR reset_period<>'NONE'))
                OR (benefit_code<>'B2B_ACTIVE_BUSINESS_NEED' AND (measure_kind<>'COUNTER' OR reset_period<>'MONTH')))
              THEN RAISE EXCEPTION 'Unsupported historical allowance configuration; preserve data and stop'; END IF;
              IF EXISTS (SELECT 1 FROM {{q}}."MembershipPackageVersion") AND
                (SELECT count(*) FROM public."MembershipBenefitDefinition" WHERE code IN
                ('AI_ASSISTANT_QUESTION','B2B_CONNECTION_REQUEST','B2B_MEETING_REQUEST','B2B_ACTIVE_BUSINESS_NEED')) <> 4
              THEN RAISE EXCEPTION 'Required legacy definitions missing'; END IF;
              IF EXISTS (SELECT 1 FROM public."MembershipBenefitDefinition" WHERE code IN
                ('AI_ASSISTANT_QUESTION','B2B_CONNECTION_REQUEST','B2B_MEETING_REQUEST','B2B_ACTIVE_BUSINESS_NEED') AND
                (status<>'ACTIVE' OR default_when_unset NOT IN ('UNLIMITED','NOT_INCLUDED') OR
                 enforced_by<>CASE WHEN code='AI_ASSISTANT_QUESTION' THEN 'company-membership-service' ELSE 'b2b-networking-service' END))
              THEN RAISE EXCEPTION 'Legacy policy differs from the supported business rules; preserve data and stop'; END IF;
              IF EXISTS (SELECT 1 FROM {{q}}."MembershipBenefitUsage" WHERE benefit_code NOT IN
                ('AI_ASSISTANT_QUESTION','B2B_CONNECTION_REQUEST','B2B_MEETING_REQUEST','B2B_ACTIVE_BUSINESS_NEED'))
              THEN RAISE EXCEPTION 'Unsupported historical usage code; preserve data and stop'; END IF;
              IF EXISTS (SELECT 1 FROM {{q}}."MembershipBenefitUsage" WHERE remaining_snapshot IS DISTINCT FROM
                CASE WHEN limit_snapshot IS NULL THEN NULL ELSE greatest(0,limit_snapshot-used_snapshot) END)
              THEN RAISE EXCEPTION 'Historical remainder differs from captured values'; END IF;
            END $guard$;
            """;
        foreach (var(code, column)in Limits)
            sql += $$"""

                ALTER TABLE {{q}}."MembershipPackageVersion" ADD COLUMN {{column}} bigint NULL;
                UPDATE {{q}}."MembershipPackageVersion" v SET {{column}} = (
                  SELECT CASE WHEN b.package_version_id IS NOT NULL THEN CASE WHEN b.included THEN b.limit_value ELSE 0 END
                    WHEN d.default_when_unset='UNLIMITED' THEN NULL ELSE 0 END
                  FROM public."MembershipBenefitDefinition" d LEFT JOIN {{q}}."MembershipPackageVersionBenefit" b
                    ON b.package_version_id=v.package_version_id AND b.benefit_code=d.code WHERE d.code='{{code}}');
                DO $verify$ BEGIN
                  IF EXISTS (SELECT 1 FROM {{q}}."MembershipPackageVersion" v
                    JOIN public."MembershipBenefitDefinition" d ON d.code='{{code}}'
                    LEFT JOIN {{q}}."MembershipPackageVersionBenefit" b ON b.package_version_id=v.package_version_id AND b.benefit_code=d.code
                    WHERE v.{{column}} IS DISTINCT FROM CASE WHEN b.package_version_id IS NOT NULL
                      THEN CASE WHEN b.included THEN b.limit_value ELSE 0 END
                      WHEN d.default_when_unset='UNLIMITED' THEN NULL ELSE 0 END)
                  THEN RAISE EXCEPTION 'Allowance backfill differs from the purchased version'; END IF;
                END $verify$;
                """;
        sql += $$"""

            ALTER TABLE {{q}}."MembershipPackageVersion" ADD CONSTRAINT "CK_PackageVersion_allowances"
              CHECK ((ai_questions_per_month IS NULL OR ai_questions_per_month >= 0) AND (connection_requests_per_month IS NULL OR connection_requests_per_month >= 0)
                AND (meeting_requests_per_month IS NULL OR meeting_requests_per_month >= 0) AND (max_open_business_needs IS NULL OR max_open_business_needs >= 0));
            ALTER TABLE {{q}}."MembershipBenefitUsage" DROP CONSTRAINT "FK_MembershipBenefitUsage_MembershipBenefitDefinition_benefit_~";
            DROP INDEX {{q}}."IX_MembershipBenefitUsage_benefit_code";
            ALTER TABLE {{q}}."MembershipBenefitUsage" DROP COLUMN remaining_snapshot;
            ALTER TABLE {{q}}."MembershipBenefitUsage" RENAME TO "MembershipAllowanceUsage";
            """;
        foreach (var pair in Constraints)
            sql += $"\nALTER TABLE {q}.\"MembershipAllowanceUsage\" RENAME CONSTRAINT \"{pair.Old}\" TO \"{pair.New}\";";
        foreach (var pair in Indexes)
            sql += $"\nALTER INDEX {q}.\"{pair.Old}\" RENAME TO \"{pair.New}\";";
        return sql + $"\nDROP TABLE {q}.\"MembershipPackageVersionBenefit\";";
    }

    public static string UpgradeAll => $$"""
        SELECT pg_advisory_xact_lock(hashtextextended('membership-allowances-cutover',0));
        DO $cutover$ DECLARE item record; BEGIN
          FOR item IN SELECT table_schema FROM information_schema.tables
            WHERE table_name='MembershipPackageVersionBenefit' AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$')
            ORDER BY table_schema LOOP
            EXECUTE replace({{Literal(UpgradeSchema("public").Replace("\"public\".", "__TARGET__."))}}, '__TARGET__', quote_ident(item.table_schema));
            IF item.table_schema <> 'public' THEN
              EXECUTE format('INSERT INTO %I."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES (%L,%L) ON CONFLICT DO NOTHING',item.table_schema,'{{AssociationMigration}}','8.0.11');
            END IF;
          END LOOP;
          IF to_regclass('public.membership_tenant_schemas') IS NOT NULL THEN
            FOR item IN SELECT schema_name FROM public.membership_tenant_schemas WHERE status='READY' LOOP
              EXECUTE format('UPDATE public.membership_tenant_schemas SET applied_migrations=(SELECT count(*) FROM %I."__EFMigrationsHistory") WHERE schema_name=%L',item.schema_name,item.schema_name);
            END LOOP;
          END IF;
        END $cutover$;
        -- RESTRICT is intentional: an unreviewed dependency aborts the whole transaction.
        DROP TABLE public."MembershipBenefitDefinition";
        """;
    public static string UpgradeCurrent => $$"""
        DO $upgrade$ BEGIN
          IF to_regclass(format('%I."MembershipPackageVersionBenefit"',current_schema())) IS NOT NULL THEN
            EXECUTE replace({{Literal(UpgradeSchema("public").Replace("\"public\".", "__TARGET__."))}},'__TARGET__',quote_ident(current_schema()));
          END IF;
        END $upgrade$;
        """;

    private static string Literal(string value) => "'" + value.Replace("'", "''") + "'";
    // Restores the old shape and logical allowances. Custom catalogue labels/timestamps require the pre-upgrade backup.
    public static string RestoreCatalogue
    {
        get
        {
            var sql = """
                CREATE TABLE IF NOT EXISTS public."MembershipBenefitDefinition" (
                  code varchar(80) NOT NULL CONSTRAINT "PK_MembershipBenefitDefinition" PRIMARY KEY,name varchar(150) NOT NULL,description varchar(4000),unit varchar(80) NOT NULL,
                  measure_kind varchar(20) NOT NULL,reset_period varchar(20) NOT NULL,default_when_unset varchar(20) NOT NULL,
                  enforced_by varchar(100) NOT NULL,status varchar(20) NOT NULL,display_order integer NOT NULL,
                  created_at timestamptz NOT NULL,updated_at timestamptz NOT NULL,version bigint NOT NULL);
                """;
            foreach (var rule in BizConnect.CompanyMembership.Domain.Rules.PackageAllowances.Rules)
                sql += $"\nINSERT INTO public.\"MembershipBenefitDefinition\" VALUES ({Literal(rule.Code)},{Literal(rule.Name)},{Literal(rule.Description)},{Literal(rule.Unit)}," + $"'{(rule.IsConcurrent ? "CONCURRENT" : "COUNTER")}','{(rule.IsConcurrent ? "NONE" : "MONTH")}','UNLIMITED',{Literal(rule.SourceService)},'ACTIVE',0,now(),now(),0) ON CONFLICT DO NOTHING;";
            return sql;
        }
    }

    public static string DowngradeSchema(string schema)
    {
        var q = Quote(schema);
        var sql = $$"""
            CREATE TABLE {{q}}."MembershipPackageVersionBenefit" (
              package_version_id uuid NOT NULL,benefit_code varchar(80) NOT NULL,included boolean NOT NULL,limit_value bigint,
              measure_kind varchar(20) NOT NULL,reset_period varchar(20) NOT NULL,
              CONSTRAINT "PK_MembershipPackageVersionBenefit" PRIMARY KEY(package_version_id,benefit_code),
              CONSTRAINT "CK_VersionBenefit_limit" CHECK(limit_value IS NULL OR limit_value >= 0),
              CONSTRAINT "FK_MembershipPackageVersionBenefit_MembershipBenefitDefinition~" FOREIGN KEY(benefit_code) REFERENCES public."MembershipBenefitDefinition"(code) ON DELETE RESTRICT,
              CONSTRAINT "FK_MembershipPackageVersionBenefit_MembershipPackageVersion_pa~" FOREIGN KEY(package_version_id) REFERENCES {{q}}."MembershipPackageVersion"(package_version_id) ON DELETE RESTRICT);
            CREATE INDEX "IX_MembershipPackageVersionBenefit_benefit_code" ON {{q}}."MembershipPackageVersionBenefit"(benefit_code);
            """;
        foreach (var(code, column)in Limits)
            sql += $$"""

                INSERT INTO {{q}}."MembershipPackageVersionBenefit"
                  SELECT package_version_id,'{{code}}',{{column}} IS DISTINCT FROM 0,{{column}},
                    '{{(code == "B2B_ACTIVE_BUSINESS_NEED" ? "CONCURRENT" : "COUNTER")}}','{{(code == "B2B_ACTIVE_BUSINESS_NEED" ? "NONE" : "MONTH")}}'
                  FROM {{q}}."MembershipPackageVersion";
                """;
        sql += $"\nALTER TABLE {q}.\"MembershipPackageVersion\" DROP CONSTRAINT \"CK_PackageVersion_allowances\";";
        foreach (var(_, column)in Limits)
            sql += $"\nALTER TABLE {q}.\"MembershipPackageVersion\" DROP COLUMN {column};";
        foreach (var pair in Constraints)
            sql += $"\nALTER TABLE {q}.\"MembershipAllowanceUsage\" RENAME CONSTRAINT \"{pair.New}\" TO \"{pair.Old}\";";
        foreach (var pair in Indexes)
            sql += $"\nALTER INDEX {q}.\"{pair.New}\" RENAME TO \"{pair.Old}\";";
        return sql + $$"""

            ALTER TABLE {{q}}."MembershipAllowanceUsage" RENAME TO "MembershipBenefitUsage";
            ALTER TABLE {{q}}."MembershipBenefitUsage" ADD COLUMN remaining_snapshot bigint NULL;
            UPDATE {{q}}."MembershipBenefitUsage" SET remaining_snapshot=CASE WHEN limit_snapshot IS NULL THEN NULL ELSE greatest(0,limit_snapshot-used_snapshot) END;
            ALTER TABLE {{q}}."MembershipBenefitUsage" ADD CONSTRAINT "FK_MembershipBenefitUsage_MembershipBenefitDefinition_benefit_~"
              FOREIGN KEY(benefit_code) REFERENCES public."MembershipBenefitDefinition"(code) ON DELETE RESTRICT;
            CREATE INDEX "IX_MembershipBenefitUsage_benefit_code" ON {{q}}."MembershipBenefitUsage"(benefit_code);
            """;
    }

    public static string DowngradeAll => RestoreCatalogue + $$"""

        DO $rollback$ DECLARE item record; BEGIN
          FOR item IN SELECT table_schema FROM information_schema.tables WHERE table_name='MembershipAllowanceUsage'
            AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$') ORDER BY table_schema LOOP
            EXECUTE replace({{Literal(DowngradeSchema("public").Replace("\"public\".", "__TARGET__."))}},'__TARGET__',quote_ident(item.table_schema));
            IF item.table_schema<>'public' THEN
              EXECUTE format('DELETE FROM %I."__EFMigrationsHistory" WHERE "MigrationId"=%L',item.table_schema,'{{AssociationMigration}}');
            END IF;
          END LOOP;
          IF to_regclass('public.membership_tenant_schemas') IS NOT NULL THEN
            FOR item IN SELECT schema_name FROM public.membership_tenant_schemas WHERE status='READY' LOOP
              EXECUTE format('UPDATE public.membership_tenant_schemas SET applied_migrations=(SELECT count(*) FROM %I."__EFMigrationsHistory") WHERE schema_name=%L',item.schema_name,item.schema_name);
            END LOOP;
          END IF;
        END $rollback$;
        """;
    public static string DowngradeCurrent => RestoreCatalogue + $$"""

        DO $rollback$ BEGIN
          IF to_regclass(format('%I."MembershipAllowanceUsage"',current_schema())) IS NOT NULL THEN
            EXECUTE replace({{Literal(DowngradeSchema("public").Replace("\"public\".", "__TARGET__."))}},'__TARGET__',quote_ident(current_schema()));
          END IF;
        END $rollback$;
        """;
}
