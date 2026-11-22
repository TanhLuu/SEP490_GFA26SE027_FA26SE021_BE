using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RetireInvoiceOverdueAndReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Never silently rewrite historical financial states or discard an active reminder.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "Invoice" WHERE status = 'OVERDUE')
                       OR EXISTS (SELECT 1 FROM "InvoiceStatusHistory" WHERE from_status = 'OVERDUE' OR to_status = 'OVERDUE') THEN
                        RAISE EXCEPTION 'Review legacy overdue invoice history before retiring overdue states.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "PaymentReminder" WHERE status <> 'CANCELLED') THEN
                        RAISE EXCEPTION 'Review and retire active payment reminders before applying this migration.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "PaymentReminder");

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
                name: "CK_Invoice_status",
                table: "Invoice");

            migrationBuilder.CreateTable(
                name: "PaymentReminder",
                columns: table => new
                {
                    payment_reminder_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reminder_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    scheduled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    triggered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentReminder", x => x.payment_reminder_id);
                    table.CheckConstraint("CK_PaymentReminder_reminder_type", "\"reminder_type\" IN ('UPCOMING_DUE', 'DUE', 'OVERDUE')");
                    table.CheckConstraint("CK_PaymentReminder_status", "\"status\" IN ('SCHEDULED', 'TRIGGERED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_PaymentReminder_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                });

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

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReminder_invoice_id",
                table: "PaymentReminder",
                column: "invoice_id");
        }
    }
}
