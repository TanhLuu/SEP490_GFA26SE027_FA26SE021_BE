using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PayOsOnlyProvider : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentWebhookEvent_provider_code",
                table: "PaymentWebhookEvent");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentChannel_provider_code",
                table: "PaymentChannel");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MerchantCredential_provider",
                table: "MerchantCredential");

            // Payment history is never deleted here: stop when any payment still belongs to a retired provider.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "PaymentIntent" i JOIN "PaymentChannel" c ON c.payment_channel_id = i.payment_channel_id WHERE c.provider_code <> 'PAYOS')
                       OR EXISTS (SELECT 1 FROM "PaymentTransaction" t JOIN "PaymentChannel" c ON c.payment_channel_id = t.payment_channel_id WHERE c.provider_code <> 'PAYOS')
                       OR EXISTS (SELECT 1 FROM "PaymentWebhookEvent" WHERE provider_code <> 'PAYOS') THEN
                        RAISE EXCEPTION 'Payments recorded on a retired provider still exist; replace or remove them before PayOsOnlyProvider.';
                    END IF;
                END $$;
                DELETE FROM "MerchantCredential" WHERE provider_code <> 'PAYOS';
                DELETE FROM "TenantPaymentConfiguration" t USING "PaymentChannel" c
                    WHERE c.payment_channel_id = t.payment_channel_id AND c.provider_code <> 'PAYOS';
                DELETE FROM "PaymentChannel" WHERE provider_code <> 'PAYOS';
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentWebhookEvent_provider_code",
                table: "PaymentWebhookEvent",
                sql: "\"provider_code\" IN ('PAYOS')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentChannel_provider_code",
                table: "PaymentChannel",
                sql: "\"provider_code\" IN ('PAYOS')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MerchantCredential_provider",
                table: "MerchantCredential",
                sql: "provider_code IN ('PAYOS')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("PayOsOnlyProvider is irreversible: the retired provider rows were deleted.");
        }
    }
}
