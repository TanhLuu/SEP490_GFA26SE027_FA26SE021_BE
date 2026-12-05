using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventFeeRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EventFeeRefund",
                columns: table => new
                {
                    event_fee_refund_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    refunded_on = table.Column<DateOnly>(type: "date", nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    confirmed_by = table.Column<Guid>(type: "uuid", nullable: false),
                    confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_by = table.Column<Guid>(type: "uuid", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoke_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventFeeRefund", x => x.event_fee_refund_id);
                    table.CheckConstraint("CK_EventFeeRefund_amount", "amount > 0");
                    table.CheckConstraint("CK_EventFeeRefund_revoked", "(status = 'REVOKED') = (revoked_at IS NOT NULL AND revoked_by IS NOT NULL AND revoke_reason IS NOT NULL)");
                    table.CheckConstraint("CK_EventFeeRefund_status", "status IN ('CONFIRMED', 'REVOKED')");
                    table.ForeignKey(
                        name: "FK_EventFeeRefund_Invoice_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoice",
                        principalColumn: "invoice_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EventFeeRefund_invoice_confirmed",
                table: "EventFeeRefund",
                column: "invoice_id",
                unique: true,
                filter: "status = 'CONFIRMED'");

            migrationBuilder.CreateIndex(
                name: "IX_EventFeeRefund_tenant_id_registration_id",
                table: "EventFeeRefund",
                columns: new[] { "tenant_id", "registration_id" });

            // Same association isolation as every other table with a tenant column (see EnableTenantRowSecurity).
            migrationBuilder.Sql("""
                ALTER TABLE "EventFeeRefund" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "EventFeeRefund" FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS bizconnect_tenant_isolation ON "EventFeeRefund";
                CREATE POLICY bizconnect_tenant_isolation ON "EventFeeRefund"
                    USING (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EventFeeRefund");
        }
    }
}
