using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveDeactivatedCompanyStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Company_status",
                schema: "public",
                table: "Company");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Company_status",
                schema: "public",
                table: "Company",
                sql: "\"status\" IN ('PENDING_VERIFICATION', 'ACTIVE', 'SUSPENDED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Company_status",
                schema: "public",
                table: "Company");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Company_status",
                schema: "public",
                table: "Company",
                sql: "\"status\" IN ('PENDING_VERIFICATION', 'ACTIVE', 'SUSPENDED', 'DEACTIVATED')");
        }
    }
}
