using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <summary>Public keeps only the platform-wide tables (<see cref="CompanyMembershipDbContext.SharedEntities"/>).
    /// Association tables exist only in association schemas; the earlier public copies are dropped when empty (a table
    /// with rows stops the migration). The model only marks them excluded from this chain, so the SQL is written here.</summary>
    public partial class KeepOnlySharedTablesInPublic : Migration
    {
        private const string AssociationTables = """
            'AssociationKnowledgeDocument', 'Membership', 'MembershipAllowanceUsage', 'MembershipApplication',
            'MembershipHistory', 'MembershipInvitation', 'MembershipPackage', 'MembershipPackagePromotion',
            'MembershipPackageSubscription', 'MembershipPackageVersion', 'MembershipReminderPolicy'
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($$"""
                DO $$
                DECLARE name text; has_rows boolean;
                BEGIN
                    FOREACH name IN ARRAY ARRAY[{{AssociationTables}}] LOOP
                        IF to_regclass(format('public.%I', name)) IS NOT NULL THEN
                            EXECUTE format('SELECT EXISTS (SELECT 1 FROM public.%I)', name) INTO has_rows;
                            IF has_rows THEN
                                RAISE EXCEPTION 'public.% still holds association data; move it to the association schemas first.', name;
                            END IF;
                        END IF;
                    END LOOP;
                    FOREACH name IN ARRAY ARRAY[{{AssociationTables}}] LOOP
                        EXECUTE format('DROP TABLE IF EXISTS public.%I CASCADE', name);
                    END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Association data stays in the association schemas; the dropped public copies were empty.
        }
    }
}
