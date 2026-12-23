using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <summary>A registration cancelled before approval stays as history but releases its tax ID and its applicant's
    /// account: both unique indexes now skip cancelled rows. No existing row changes. Reverting stops, with nothing lost,
    /// while cancelled registrations exist.</summary>
    public partial class ReleaseCancelledRegistrations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistrationHistory_from_status",
                schema: "public",
                table: "BusinessRegistrationHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistrationHistory_to_status",
                schema: "public",
                table: "BusinessRegistrationHistory");

            migrationBuilder.DropIndex(
                name: "UX_BusinessRegistration_ApplicantAccount",
                schema: "public",
                table: "BusinessRegistration");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistration_status",
                schema: "public",
                table: "BusinessRegistration");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "registration_cancelled_at",
                schema: "public",
                table: "Company",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company",
                column: "tax_id_index",
                unique: true,
                filter: "registration_cancelled_at IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistrationHistory_from_status",
                schema: "public",
                table: "BusinessRegistrationHistory",
                sql: "\"from_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistrationHistory_to_status",
                schema: "public",
                table: "BusinessRegistrationHistory",
                sql: "\"to_status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'CANCELLED')");

            migrationBuilder.CreateIndex(
                name: "UX_BusinessRegistration_ApplicantAccount",
                schema: "public",
                table: "BusinessRegistration",
                column: "applicant_account_id",
                unique: true,
                filter: "status <> 'CANCELLED'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistration_status",
                schema: "public",
                table: "BusinessRegistration",
                sql: "\"status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED', 'CANCELLED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistrationHistory_from_status",
                schema: "public",
                table: "BusinessRegistrationHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistrationHistory_to_status",
                schema: "public",
                table: "BusinessRegistrationHistory");

            migrationBuilder.DropIndex(
                name: "UX_BusinessRegistration_ApplicantAccount",
                schema: "public",
                table: "BusinessRegistration");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessRegistration_status",
                schema: "public",
                table: "BusinessRegistration");

            migrationBuilder.DropColumn(
                name: "registration_cancelled_at",
                schema: "public",
                table: "Company");

            migrationBuilder.CreateIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company",
                column: "tax_id_index",
                unique: true);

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

            migrationBuilder.CreateIndex(
                name: "UX_BusinessRegistration_ApplicantAccount",
                schema: "public",
                table: "BusinessRegistration",
                column: "applicant_account_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessRegistration_status",
                schema: "public",
                table: "BusinessRegistration",
                sql: "\"status\" IN ('DRAFT', 'SUBMITTED', 'UNDER_REVIEW', 'NEED_MORE_INFO', 'APPROVED')");
        }
    }
}
