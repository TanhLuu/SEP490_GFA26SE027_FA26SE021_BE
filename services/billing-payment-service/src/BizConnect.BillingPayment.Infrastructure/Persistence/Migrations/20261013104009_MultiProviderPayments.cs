using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MultiProviderPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationBatch_provider_code",
                table: "ReconciliationBatch");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentWebhookEvent_provider_code",
                table: "PaymentWebhookEvent");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentChannel_provider_code",
                table: "PaymentChannel");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationBatch_provider_code",
                table: "ReconciliationBatch",
                sql: "\"provider_code\" IN ('PAYOS')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentWebhookEvent_provider_code",
                table: "PaymentWebhookEvent",
                sql: "\"provider_code\" IN ('PAYOS')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentChannel_provider_code",
                table: "PaymentChannel",
                sql: "\"provider_code\" IN ('PAYOS')");

            // PayOS channel row, INACTIVE until an operator activates it and sets Payments:Provider=PAYOS.
            migrationBuilder.Sql("""
                INSERT INTO "PaymentChannel" (payment_channel_id, code, provider_code, channel_type, display_name, status)
                VALUES ('7c0b9f1e-5a3d-4c2b-9e61-0d4f2a8b6c01', 'PAYOS', 'PAYOS', 'ONLINE_GATEWAY', 'PayOS (VietQR)', 'INACTIVE')
                ON CONFLICT (code) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Refuses (FK) when PayOS intents exist, which keeps their financial history intact.
            migrationBuilder.Sql("DELETE FROM \"PaymentChannel\" WHERE code = 'PAYOS' AND provider_code = 'PAYOS';");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationBatch_provider_code",
                table: "ReconciliationBatch");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentWebhookEvent_provider_code",
                table: "PaymentWebhookEvent");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentChannel_provider_code",
                table: "PaymentChannel");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationBatch_provider_code",
                table: "ReconciliationBatch",
                sql: "\"provider_code\" IN ('PAYOS')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentWebhookEvent_provider_code",
                table: "PaymentWebhookEvent",
                sql: "\"provider_code\" IN ('PAYOS')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentChannel_provider_code",
                table: "PaymentChannel",
                sql: "\"provider_code\" IN ('PAYOS')");
        }
    }
}
