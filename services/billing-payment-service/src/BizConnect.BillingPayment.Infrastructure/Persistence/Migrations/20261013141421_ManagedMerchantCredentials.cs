using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ManagedMerchantCredentials : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "merchant_credential_id",
                table: "PaymentIntent",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MerchantCredential",
                columns: table => new
                {
                    merchant_credential_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    scope_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tenant_payment_configuration_id = table.Column<Guid>(type: "uuid", nullable: true),
                    merchant_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    credential_ciphertext = table.Column<byte[]>(type: "bytea", nullable: false),
                    credential_key_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    is_current = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MerchantCredential", x => x.merchant_credential_id);
                    table.CheckConstraint("CK_MerchantCredential_ciphertext", "octet_length(credential_ciphertext) >= 30");
                    table.CheckConstraint("CK_MerchantCredential_provider", "provider_code IN ('PAYOS')");
                    table.CheckConstraint("CK_MerchantCredential_scope", "(scope_type = 'PLATFORM' AND scope_id = '00000000-0000-0000-0000-000000000000' AND tenant_payment_configuration_id IS NULL) OR (scope_type = 'TENANT' AND scope_id <> '00000000-0000-0000-0000-000000000000' AND tenant_payment_configuration_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_MerchantCredential_PaymentChannel_payment_channel_id",
                        column: x => x.payment_channel_id,
                        principalTable: "PaymentChannel",
                        principalColumn: "payment_channel_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MerchantCredential_TenantPaymentConfiguration_tenant_paymen~",
                        column: x => x.tenant_payment_configuration_id,
                        principalTable: "TenantPaymentConfiguration",
                        principalColumn: "tenant_payment_configuration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntent_merchant_credential_id",
                table: "PaymentIntent",
                column: "merchant_credential_id");

            migrationBuilder.CreateIndex(
                name: "IX_MerchantCredential_payment_channel_id",
                table: "MerchantCredential",
                column: "payment_channel_id");

            migrationBuilder.CreateIndex(
                name: "IX_MerchantCredential_scope_type_scope_id_payment_channel_id",
                table: "MerchantCredential",
                columns: new[] { "scope_type", "scope_id", "payment_channel_id" },
                unique: true,
                filter: "is_current = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_MerchantCredential_tenant_payment_configuration_id",
                table: "MerchantCredential",
                column: "tenant_payment_configuration_id");

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentIntent_MerchantCredential_merchant_credential_id",
                table: "PaymentIntent",
                column: "merchant_credential_id",
                principalTable: "MerchantCredential",
                principalColumn: "merchant_credential_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentIntent_MerchantCredential_merchant_credential_id",
                table: "PaymentIntent");

            migrationBuilder.DropTable(
                name: "MerchantCredential");

            migrationBuilder.DropIndex(
                name: "IX_PaymentIntent_merchant_credential_id",
                table: "PaymentIntent");

            migrationBuilder.DropColumn(
                name: "merchant_credential_id",
                table: "PaymentIntent");
        }
    }
}
