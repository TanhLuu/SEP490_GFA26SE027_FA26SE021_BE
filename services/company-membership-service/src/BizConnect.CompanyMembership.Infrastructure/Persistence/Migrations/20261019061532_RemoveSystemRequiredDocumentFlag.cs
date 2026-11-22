using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSystemRequiredDocumentFlag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_RegistrationDocumentType_system_required",
                table: "RegistrationDocumentType");

            migrationBuilder.DropColumn(
                name: "is_system_required",
                table: "RegistrationDocumentType");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_system_required",
                table: "RegistrationDocumentType",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Downgrade never turns an SA-selected optional type back into a mandatory one.
            migrationBuilder.Sql("""
                UPDATE "RegistrationDocumentType" SET is_system_required = TRUE
                WHERE code = 'BUSINESS_REGISTRATION_CERTIFICATE' AND is_required;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_RegistrationDocumentType_system_required",
                table: "RegistrationDocumentType",
                sql: "NOT \"is_system_required\" OR \"is_required\"");
        }
    }
}
