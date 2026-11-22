using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveRefundSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Fail closed if a different environment has financial history or non-seed requests.
            // Hold the locks until the migration transaction commits to exclude concurrent writes.
            migrationBuilder.Sql("""
                LOCK TABLE "Refund", "PaymentTransaction", "Invoice", "InvoiceStatusHistory" IN ACCESS EXCLUSIVE MODE;
                DO $guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "PaymentTransaction" WHERE transaction_type = 'REFUND')
                       OR EXISTS (SELECT 1 FROM "Invoice" WHERE status = 'REFUNDED')
                       OR EXISTS (SELECT 1 FROM "InvoiceStatusHistory" WHERE from_status = 'REFUNDED' OR to_status = 'REFUNDED')
                       OR EXISTS (SELECT 1 FROM "Refund" WHERE status <> 'REJECTED'
                           OR provider_refund_id IS NOT NULL
                           OR reason NOT LIKE '[DEMO LOCAL 2026-10-13]%') THEN
                        RAISE EXCEPTION 'Cannot remove refund support while non-seed requests or financial history exist';
                    END IF;
                END $guard$;
                """);

            migrationBuilder.DropTable(
                name: "Refund");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentTransaction_transaction_type",
                table: "PaymentTransaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_InvoiceStatusHistory_from_status",
                table: "InvoiceStatusHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_InvoiceStatusHistory_to_status",
                table: "InvoiceStatusHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Invoice_status",
                table: "Invoice");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentTransaction_transaction_type",
                table: "PaymentTransaction",
                sql: "\"transaction_type\" IN ('PAYMENT')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InvoiceStatusHistory_from_status",
                table: "InvoiceStatusHistory",
                sql: "\"from_status\" IS NULL OR \"from_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InvoiceStatusHistory_to_status",
                table: "InvoiceStatusHistory",
                sql: "\"to_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Invoice_status",
                table: "Invoice",
                sql: "\"status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentTransaction_transaction_type",
                table: "PaymentTransaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_InvoiceStatusHistory_from_status",
                table: "InvoiceStatusHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_InvoiceStatusHistory_to_status",
                table: "InvoiceStatusHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Invoice_status",
                table: "Invoice");

            migrationBuilder.CreateTable(
                name: "Refund",
                columns: table => new
                {
                    refund_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_refund_id = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: true),
                    reason = table.Column<string>(type: "text", nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Refund", x => x.refund_id);
                    table.CheckConstraint("CK_Refund_amount", "\"amount\" > 0");
                    table.CheckConstraint("CK_Refund_status", "\"status\" IN ('REQUESTED', 'APPROVED', 'PROCESSING', 'SUCCEEDED', 'FAILED', 'REJECTED')");
                    table.ForeignKey(
                        name: "FK_Refund_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Refund_PaymentTransaction_original_transaction_id",
                        column: x => x.original_transaction_id,
                        principalTable: "PaymentTransaction",
                        principalColumn: "payment_transaction_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentTransaction_transaction_type",
                table: "PaymentTransaction",
                sql: "\"transaction_type\" IN ('PAYMENT', 'REFUND')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InvoiceStatusHistory_from_status",
                table: "InvoiceStatusHistory",
                sql: "\"from_status\" IS NULL OR \"from_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID', 'REFUNDED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InvoiceStatusHistory_to_status",
                table: "InvoiceStatusHistory",
                sql: "\"to_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID', 'REFUNDED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Invoice_status",
                table: "Invoice",
                sql: "\"status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'OVERDUE', 'VOID', 'REFUNDED')");

            migrationBuilder.CreateIndex(
                name: "IX_Refund_invoice_id",
                table: "Refund",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_Refund_original_transaction_id",
                table: "Refund",
                column: "original_transaction_id");

            migrationBuilder.CreateIndex(
                name: "IX_Refund_provider_refund_id",
                table: "Refund",
                column: "provider_refund_id",
                unique: true,
                filter: "\"provider_refund_id\" IS NOT NULL");
        }
    }
}
