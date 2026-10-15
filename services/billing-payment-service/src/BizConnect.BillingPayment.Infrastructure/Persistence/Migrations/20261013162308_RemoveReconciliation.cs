using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReconciliationItem");

            migrationBuilder.DropTable(
                name: "ReconciliationBatch");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReconciliationBatch",
                columns: table => new
                {
                    reconciliation_batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    provider_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationBatch", x => x.reconciliation_batch_id);
                    table.CheckConstraint("CK_ReconciliationBatch_period", "\"period_end\" > \"period_start\"");
                    table.CheckConstraint("CK_ReconciliationBatch_provider_code", "\"provider_code\" IN ('PAYOS')");
                    table.CheckConstraint("CK_ReconciliationBatch_status", "\"status\" IN ('OPEN', 'MATCHED', 'NEED_REVIEW', 'CLOSED')");
                });

            migrationBuilder.CreateTable(
                name: "ReconciliationItem",
                columns: table => new
                {
                    reconciliation_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    match_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    note = table.Column<string>(type: "text", nullable: true),
                    payment_transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    provider_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    provider_transaction_id = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    reconciliation_batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    system_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationItem", x => x.reconciliation_item_id);
                    table.CheckConstraint("CK_ReconciliationItem_amounts", "\"provider_amount\" >= 0 AND (\"system_amount\" IS NULL OR \"system_amount\" >= 0)");
                    table.CheckConstraint("CK_ReconciliationItem_match_status", "\"match_status\" IN ('MATCHED', 'MISSING_SYSTEM', 'MISSING_PROVIDER', 'AMOUNT_MISMATCH')");
                    table.ForeignKey(
                        name: "FK_ReconciliationItem_PaymentTransaction_payment_transaction_id",
                        column: x => x.payment_transaction_id,
                        principalTable: "PaymentTransaction",
                        principalColumn: "payment_transaction_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationItem_ReconciliationBatch_reconciliation_batch~",
                        column: x => x.reconciliation_batch_id,
                        principalTable: "ReconciliationBatch",
                        principalColumn: "reconciliation_batch_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationItem_payment_transaction_id",
                table: "ReconciliationItem",
                column: "payment_transaction_id");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationItem_reconciliation_batch_id",
                table: "ReconciliationItem",
                column: "reconciliation_batch_id");
        }
    }
}
