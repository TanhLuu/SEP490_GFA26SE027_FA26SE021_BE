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

            // Retired PaymentChannel defaults are no longer initialized.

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
