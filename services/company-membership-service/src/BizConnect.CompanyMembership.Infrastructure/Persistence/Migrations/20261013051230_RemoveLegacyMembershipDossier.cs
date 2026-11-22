using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLegacyMembershipDossier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Do not discard an obligation that still depends on the retired invoice flow.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (
                        SELECT 1 FROM public."Membership" m
                        WHERE m.billing_invoice_id IS NOT NULL AND NOT EXISTS (
                            SELECT 1 FROM public."MembershipPackageSubscription" s
                            WHERE s.membership_id=m.membership_id AND s.billing_invoice_id=m.billing_invoice_id)
                    ) THEN
                        RAISE EXCEPTION 'Adopt existing membership invoices into package subscriptions before removing the legacy dossier.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM public."OutboxMessage"
                        WHERE event_type='company.membership.fee_invoice_requested.v1' AND status<>'PUBLISHED') THEN
                        RAISE EXCEPTION 'Resolve pending legacy membership fee requests before removing the legacy invoice flow.';
                    END IF;
                END $$;
                UPDATE public."MembershipApplication" SET status='DRAFT',updated_at=now(),version=version+1
                WHERE status='NEED_MORE_INFO';
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_MembershipApplication_MembershipPackage_approved_package_id",
                table: "MembershipApplication");

            migrationBuilder.DropForeignKey(
                name: "FK_MembershipApplication_MembershipPackage_requested_package_id",
                table: "MembershipApplication");

            migrationBuilder.DropForeignKey(
                name: "FK_MembershipChangeRequest_MembershipPackage_requested_package~",
                table: "MembershipChangeRequest");

            migrationBuilder.DropTable(
                name: "MembershipApplicationDocument");

            migrationBuilder.DropTable(
                name: "MembershipInformationRequest");

            migrationBuilder.DropTable(
                name: "MembershipPackageBenefit");

            migrationBuilder.DropTable(
                name: "MembershipApplicationRequirement");

            migrationBuilder.DropTable(
                name: "MembershipRequirement");

            migrationBuilder.DropIndex(
                name: "IX_MembershipChangeRequest_requested_package_id",
                table: "MembershipChangeRequest");

            migrationBuilder.DropIndex(
                name: "IX_MembershipApplication_approved_package_id",
                table: "MembershipApplication");

            migrationBuilder.DropIndex(
                name: "IX_MembershipApplication_requested_package_id",
                table: "MembershipApplication");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MembershipApplication_status",
                table: "MembershipApplication");

            migrationBuilder.DropColumn(
                name: "requested_package_id",
                table: "MembershipChangeRequest");

            migrationBuilder.DropColumn(
                name: "approved_package_id",
                table: "MembershipApplication");

            migrationBuilder.DropColumn(
                name: "requested_package_id",
                table: "MembershipApplication");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MembershipApplication_status",
                table: "MembershipApplication",
                sql: "\"status\" IN ('DRAFT', 'SUBMITTED', 'APPROVED', 'REJECTED', 'WITHDRAWN')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Removed legacy dossier data cannot be recovered by recreating empty tables. Restore the verified pre-migration backup instead.");
        }
    }
}
