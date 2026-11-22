using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TenantSubdomain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "subdomain",
                table: "tenants",
                type: "character varying(63)",
                maxLength: 63,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_tenants_subdomain",
                table: "tenants",
                column: "subdomain",
                unique: true,
                filter: "subdomain IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenants_subdomain",
                table: "tenants",
                sql: "subdomain IS NULL OR subdomain ~ '^[a-z0-9](?:[a-z0-9-]{1,61}[a-z0-9])?$'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_tenants_subdomain",
                table: "tenants");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenants_subdomain",
                table: "tenants");

            migrationBuilder.DropColumn(
                name: "subdomain",
                table: "tenants");
        }
    }
}
