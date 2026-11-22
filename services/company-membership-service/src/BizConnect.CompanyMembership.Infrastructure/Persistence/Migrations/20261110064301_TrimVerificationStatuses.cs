using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrimVerificationStatuses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyVerificationHistory_from_status",
                schema: "public",
                table: "CompanyVerificationHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyVerificationHistory_to_status",
                schema: "public",
                table: "CompanyVerificationHistory");

            migrationBuilder.DropIndex(
                name: "UX_CompanyVerificationCase_open",
                schema: "public",
                table: "CompanyVerificationCase");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyVerificationCase_status",
                schema: "public",
                table: "CompanyVerificationCase");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyVerificationHistory_from_status",
                schema: "public",
                table: "CompanyVerificationHistory",
                sql: "\"from_status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'APPROVED', 'REJECTED', 'CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyVerificationHistory_to_status",
                schema: "public",
                table: "CompanyVerificationHistory",
                sql: "\"to_status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'APPROVED', 'REJECTED', 'CANCELLED')");

            migrationBuilder.CreateIndex(
                name: "UX_CompanyVerificationCase_open",
                schema: "public",
                table: "CompanyVerificationCase",
                columns: new[] { "company_id", "kind" },
                unique: true,
                filter: "\"status\" IN ('AWAITING_OWNER', 'SUBMITTED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyVerificationCase_status",
                schema: "public",
                table: "CompanyVerificationCase",
                sql: "\"status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'APPROVED', 'REJECTED', 'CANCELLED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyVerificationHistory_from_status",
                schema: "public",
                table: "CompanyVerificationHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyVerificationHistory_to_status",
                schema: "public",
                table: "CompanyVerificationHistory");

            migrationBuilder.DropIndex(
                name: "UX_CompanyVerificationCase_open",
                schema: "public",
                table: "CompanyVerificationCase");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyVerificationCase_status",
                schema: "public",
                table: "CompanyVerificationCase");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyVerificationHistory_from_status",
                schema: "public",
                table: "CompanyVerificationHistory",
                sql: "\"from_status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'UNDER_REVIEW', 'APPROVED', 'REJECTED', 'CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyVerificationHistory_to_status",
                schema: "public",
                table: "CompanyVerificationHistory",
                sql: "\"to_status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'UNDER_REVIEW', 'APPROVED', 'REJECTED', 'CANCELLED')");

            migrationBuilder.CreateIndex(
                name: "UX_CompanyVerificationCase_open",
                schema: "public",
                table: "CompanyVerificationCase",
                columns: new[] { "company_id", "kind" },
                unique: true,
                filter: "\"status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'UNDER_REVIEW')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyVerificationCase_status",
                schema: "public",
                table: "CompanyVerificationCase",
                sql: "\"status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'UNDER_REVIEW', 'APPROVED', 'REJECTED', 'CANCELLED')");
        }
    }
}
