using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TemporaryTenantSuspension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "reason",
                table: "tenant_status_history",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM tenants WHERE status = 'SUSPENDED') THEN
                        RAISE EXCEPTION 'Restore temporarily suspended tenants before downgrading the application.';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropColumn(
                name: "reason",
                table: "tenant_status_history");
        }
    }
}
