using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations
{
    /// <inheritdoc />
    public partial class AddMembershipReminderPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MembershipReminderPolicy",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    days_before = table.Column<int[]>(type: "integer[]", nullable: false),
                    updated_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipReminderPolicy", x => x.tenant_id);
                    table.CheckConstraint("CK_MembershipReminderPolicy_days", "cardinality(days_before) <= 6 AND 1 <= ALL(days_before) AND 60 >= ALL(days_before)");
                });

            // Row-level security for the new tenant_id table (idempotent: the same block as the other tenant tables).
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    item record;
                    predicate text;
                BEGIN
                    FOR item IN
                        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
                        FROM information_schema.columns c
                        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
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
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MembershipReminderPolicy");
        }
    }
}
