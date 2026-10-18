using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RequireFullInvoiceSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing financial evidence must be reviewed, never rewritten to fit the new policy.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "Invoice" WHERE status = 'PARTIALLY_PAID'
                        OR (status = 'PAID' AND paid_amount <> total_amount)
                        OR (status <> 'PAID' AND paid_amount <> 0))
                       OR EXISTS (SELECT 1 FROM "InvoiceStatusHistory"
                           WHERE from_status = 'PARTIALLY_PAID' OR to_status = 'PARTIALLY_PAID') THEN
                        RAISE EXCEPTION 'Review existing partial invoice payments and history before requiring full settlement.';
                    END IF;
                END $$;
                """);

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
                name: "CK_InvoiceStatusHistory_from_status",
                table: "InvoiceStatusHistory",
                sql: "\"from_status\" IS NULL OR \"from_status\" IN ('DRAFT', 'ISSUED', 'PAID', 'VOID')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InvoiceStatusHistory_to_status",
                table: "InvoiceStatusHistory",
                sql: "\"to_status\" IN ('DRAFT', 'ISSUED', 'PAID', 'VOID')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Invoice_full_settlement",
                table: "Invoice",
                sql: "(\"status\" = 'PAID' AND \"paid_amount\" = \"total_amount\") OR (\"status\" <> 'PAID' AND \"paid_amount\" = 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Invoice_status",
                table: "Invoice",
                sql: "\"status\" IN ('DRAFT', 'ISSUED', 'PAID', 'VOID')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_InvoiceStatusHistory_from_status",
                table: "InvoiceStatusHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_InvoiceStatusHistory_to_status",
                table: "InvoiceStatusHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Invoice_full_settlement",
                table: "Invoice");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Invoice_status",
                table: "Invoice");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InvoiceStatusHistory_from_status",
                table: "InvoiceStatusHistory",
                sql: "\"from_status\" IS NULL OR \"from_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'VOID')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InvoiceStatusHistory_to_status",
                table: "InvoiceStatusHistory",
                sql: "\"to_status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'VOID')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Invoice_status",
                table: "Invoice",
                sql: "\"status\" IN ('DRAFT', 'ISSUED', 'PARTIALLY_PAID', 'PAID', 'VOID')");
        }
    }
}
