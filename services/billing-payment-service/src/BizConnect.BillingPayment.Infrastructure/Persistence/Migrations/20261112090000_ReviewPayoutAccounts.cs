using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Association receiving accounts need a Super Admin's approval and carry their bank account. Existing accounts
    /// keep receiving (APPROVED); their bank details are filled the next time the association submits its account.
    /// </summary>
    public partial class ReviewPayoutAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "review_status",
                table: "PayoutAccount",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "APPROVED");

            migrationBuilder.AddColumn<string>(name: "bank_bin", table: "PayoutAccount", type: "character varying(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "bank_name", table: "PayoutAccount", type: "character varying(200)", maxLength: 200, nullable: true);
            migrationBuilder.AddColumn<string>(name: "account_number", table: "PayoutAccount", type: "character varying(40)", maxLength: 40, nullable: true);
            migrationBuilder.AddColumn<string>(name: "account_holder", table: "PayoutAccount", type: "character varying(200)", maxLength: 200, nullable: true);
            migrationBuilder.AddColumn<string>(name: "provider_bank_bin", table: "PayoutAccount", type: "character varying(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "provider_account_number", table: "PayoutAccount", type: "character varying(40)", maxLength: 40, nullable: true);
            migrationBuilder.AddColumn<string>(name: "provider_account_name", table: "PayoutAccount", type: "character varying(200)", maxLength: 200, nullable: true);
            migrationBuilder.AddColumn<DateTimeOffset>(name: "provider_checked_at", table: "PayoutAccount", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "submitted_by", table: "PayoutAccount", type: "uuid", nullable: true);
            migrationBuilder.AddColumn<DateTimeOffset>(name: "submitted_at", table: "PayoutAccount", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "reviewed_by", table: "PayoutAccount", type: "uuid", nullable: true);
            migrationBuilder.AddColumn<DateTimeOffset>(name: "reviewed_at", table: "PayoutAccount", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<string>(name: "review_note", table: "PayoutAccount", type: "character varying(1000)", maxLength: 1000, nullable: true);

            // The default only fills existing rows; new rows always state their review status.
            migrationBuilder.Sql("""ALTER TABLE "PayoutAccount" ALTER COLUMN review_status DROP DEFAULT;""");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PayoutAccount_review_status",
                table: "PayoutAccount",
                sql: "review_status IN ('PENDING', 'APPROVED', 'REJECTED', 'WITHDRAWN')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PayoutAccount_active_approved",
                table: "PayoutAccount",
                sql: "status <> 'ACTIVE' OR review_status = 'APPROVED'");

            migrationBuilder.CreateIndex(
                name: "IX_PayoutAccount_tenant_id_pending",
                table: "PayoutAccount",
                column: "tenant_id",
                unique: true,
                filter: "review_status = 'PENDING'");

            migrationBuilder.CreateIndex(
                name: "IX_PayoutAccount_review_queue",
                table: "PayoutAccount",
                columns: new[] { "review_status", "submitted_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_PayoutAccount_review_queue", table: "PayoutAccount");
            migrationBuilder.DropIndex(name: "IX_PayoutAccount_tenant_id_pending", table: "PayoutAccount");
            migrationBuilder.DropCheckConstraint(name: "CK_PayoutAccount_active_approved", table: "PayoutAccount");
            migrationBuilder.DropCheckConstraint(name: "CK_PayoutAccount_review_status", table: "PayoutAccount");
            foreach (var column in new[] { "review_status", "bank_bin", "bank_name", "account_number", "account_holder", "provider_bank_bin", "provider_account_number", "provider_account_name", "provider_checked_at", "submitted_by", "submitted_at", "reviewed_by", "reviewed_at", "review_note" })
                migrationBuilder.DropColumn(name: column, table: "PayoutAccount");
        }
    }
}
