using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrimRegistrationStatuses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistrationHistory_from_status",
                schema: "public",
                table: "BusinessRegistrationHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistrationHistory_to_status",
                schema: "public",
                table: "BusinessRegistrationHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistration_status",
                schema: "public",
                table: "BusinessRegistration");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistrationHistory_from_status",
                schema: "public",
                table: "BusinessRegistrationHistory",
                sql: "\"from_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistrationHistory_to_status",
                schema: "public",
                table: "BusinessRegistrationHistory",
                sql: "\"to_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistration_status",
                schema: "public",
                table: "BusinessRegistration",
                sql: "\"status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistrationHistory_from_status",
                schema: "public",
                table: "BusinessRegistrationHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistrationHistory_to_status",
                schema: "public",
                table: "BusinessRegistrationHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistration_status",
                schema: "public",
                table: "BusinessRegistration");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistrationHistory_from_status",
                schema: "public",
                table: "BusinessRegistrationHistory",
                sql: "\"from_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistrationHistory_to_status",
                schema: "public",
                table: "BusinessRegistrationHistory",
                sql: "\"to_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistration_status",
                schema: "public",
                table: "BusinessRegistration",
                sql: "\"status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED')");
        }
    }
}
