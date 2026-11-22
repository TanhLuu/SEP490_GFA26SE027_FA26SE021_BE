using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConsolidatePayoutAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentIntent_MerchantCredential_merchant_credential_id",
                table: "PaymentIntent");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentIntent_PaymentChannel_payment_channel_id",
                table: "PaymentIntent");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentIntent_TenantPaymentConfiguration_tenant_payment_con~",
                table: "PaymentIntent");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTransaction_PaymentChannel_payment_channel_id",
                table: "PaymentTransaction");

            migrationBuilder.CreateTable(
                name: "PayoutAccount",
                columns: table => new
                {
                    payout_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    merchant_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    credential_ciphertext = table.Column<byte[]>(type: "bytea", nullable: false),
                    credential_key_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayoutAccount", x => x.payout_account_id);
                    table.CheckConstraint("CK_PayoutAccount_active_keys", "status <> 'ACTIVE' OR (octet_length(credential_ciphertext) >= 30 AND credential_key_version <> '')");
                    table.CheckConstraint("CK_PayoutAccount_scope", "(scope_type = 'PLATFORM' AND tenant_id IS NULL) OR (scope_type = 'TENANT' AND tenant_id IS NOT NULL AND tenant_id <> '00000000-0000-0000-0000-000000000000'::uuid)");
                    table.CheckConstraint("CK_PayoutAccount_status", "status IN ('ACTIVE', 'INACTIVE')");
                });

            // PayOS keys are not carried over: finished checkouts keep an INACTIVE account without keys,
            // and the Super Admin / Association Admin enter their keys again after this migration.
            migrationBuilder.Sql("""
SELECT set_config('app.tenant_scope', 'system', true); -- row-level security would otherwise hide every tenant's rows
LOCK TABLE "PaymentIntent", "PaymentTransaction" IN ACCESS EXCLUSIVE MODE;
DO $guard$
BEGIN
    IF EXISTS (SELECT 1 FROM "PaymentIntent" WHERE status IN ('CREATED', 'PENDING')) THEN
        RAISE EXCEPTION 'Close or cancel open checkouts before consolidating payout accounts; no data changed.';
    END IF;
    IF EXISTS (SELECT 1 FROM "PaymentIntent" WHERE coalesce(destination_reference_snapshot, '') = '' OR length(destination_reference_snapshot) > 100)
       OR EXISTS (SELECT 1 FROM "PaymentTransaction" WHERE payment_intent_id IS NULL) THEN
        RAISE EXCEPTION 'A checkout has no merchant or a transaction has no checkout; no data changed.';
    END IF;
END $guard$;
CREATE TEMP TABLE payout_map ON COMMIT DROP AS
SELECT tenant_id, merchant_id, gen_random_uuid() AS payout_account_id
FROM (SELECT DISTINCT CASE WHEN i.source_type = 'PLATFORM_SUBSCRIPTION' THEN NULL ELSE i.payee_id END AS tenant_id,
             p.destination_reference_snapshot AS merchant_id
      FROM "PaymentIntent" p JOIN "Invoice" i USING (invoice_id)) used;
INSERT INTO "PayoutAccount" (payout_account_id, scope_type, tenant_id, merchant_id, credential_ciphertext, credential_key_version, status, created_at, updated_at, version)
SELECT payout_account_id, CASE WHEN tenant_id IS NULL THEN 'PLATFORM' ELSE 'TENANT' END, tenant_id, merchant_id, ''::bytea, '', 'INACTIVE', now(), now(), gen_random_uuid()
FROM payout_map;
UPDATE "PaymentIntent" p SET payment_channel_id = m.payout_account_id
FROM "Invoice" i, payout_map m
WHERE i.invoice_id = p.invoice_id AND m.merchant_id = p.destination_reference_snapshot
  AND m.tenant_id IS NOT DISTINCT FROM CASE WHEN i.source_type = 'PLATFORM_SUBSCRIPTION' THEN NULL ELSE i.payee_id END;
UPDATE "PaymentTransaction" t SET payment_channel_id = p.payment_channel_id
FROM "PaymentIntent" p WHERE p.payment_intent_id = t.payment_intent_id;
ALTER TABLE "PayoutAccount" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "PayoutAccount" FORCE ROW LEVEL SECURITY;
CREATE POLICY bizconnect_tenant_isolation ON "PayoutAccount"
USING (coalesce(current_setting('app.tenant_scope', true), '') = 'system' OR (current_setting('app.tenant_scope', true) = 'tenant' AND tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid))
WITH CHECK (coalesce(current_setting('app.tenant_scope', true), '') = 'system' OR (current_setting('app.tenant_scope', true) = 'tenant' AND tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid));
""");

            migrationBuilder.DropTable(
                name: "MerchantCredential");

            migrationBuilder.DropTable(
                name: "TenantPaymentConfiguration");

            migrationBuilder.DropTable(
                name: "PaymentChannel");

            migrationBuilder.DropIndex(
                name: "IX_PaymentIntent_merchant_credential_id",
                table: "PaymentIntent");

            migrationBuilder.DropIndex(
                name: "IX_PaymentIntent_tenant_payment_configuration_id",
                table: "PaymentIntent");

            migrationBuilder.DropColumn(
                name: "merchant_credential_id",
                table: "PaymentIntent");

            migrationBuilder.DropColumn(
                name: "tenant_payment_configuration_id",
                table: "PaymentIntent");

            migrationBuilder.RenameColumn(
                name: "payment_channel_id",
                table: "PaymentTransaction",
                newName: "payout_account_id");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransaction_payment_channel_id",
                table: "PaymentTransaction",
                newName: "IX_PaymentTransaction_payout_account_id");

            migrationBuilder.RenameColumn(
                name: "payment_channel_id",
                table: "PaymentIntent",
                newName: "payout_account_id");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentIntent_payment_channel_id",
                table: "PaymentIntent",
                newName: "IX_PaymentIntent_payout_account_id");

            migrationBuilder.CreateIndex(
                name: "IX_PayoutAccount_scope_type",
                table: "PayoutAccount",
                column: "scope_type",
                unique: true,
                filter: "status = 'ACTIVE' AND tenant_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PayoutAccount_tenant_id",
                table: "PayoutAccount",
                column: "tenant_id",
                unique: true,
                filter: "status = 'ACTIVE' AND tenant_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentIntent_PayoutAccount_payout_account_id",
                table: "PaymentIntent",
                column: "payout_account_id",
                principalTable: "PayoutAccount",
                principalColumn: "payout_account_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTransaction_PayoutAccount_payout_account_id",
                table: "PaymentTransaction",
                column: "payout_account_id",
                principalTable: "PayoutAccount",
                principalColumn: "payout_account_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DO $$ BEGIN IF EXISTS (SELECT 1 FROM "PayoutAccount") THEN RAISE EXCEPTION 'Restore the pre-migration backup to roll back: the old payment channel and merchant rows cannot be rebuilt by Down.'; END IF; END $$;""");
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentIntent_PayoutAccount_payout_account_id",
                table: "PaymentIntent");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTransaction_PayoutAccount_payout_account_id",
                table: "PaymentTransaction");

            migrationBuilder.DropTable(
                name: "PayoutAccount");

            migrationBuilder.RenameColumn(
                name: "payout_account_id",
                table: "PaymentTransaction",
                newName: "payment_channel_id");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransaction_payout_account_id",
                table: "PaymentTransaction",
                newName: "IX_PaymentTransaction_payment_channel_id");

            migrationBuilder.RenameColumn(
                name: "payout_account_id",
                table: "PaymentIntent",
                newName: "payment_channel_id");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentIntent_payout_account_id",
                table: "PaymentIntent",
                newName: "IX_PaymentIntent_payment_channel_id");

            migrationBuilder.AddColumn<Guid>(
                name: "merchant_credential_id",
                table: "PaymentIntent",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_payment_configuration_id",
                table: "PaymentIntent",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PaymentChannel",
                columns: table => new
                {
                    payment_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    provider_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentChannel", x => x.payment_channel_id);
                    table.CheckConstraint("CK_PaymentChannel_channel_type", "\"channel_type\" IN ('ONLINE_GATEWAY')");
                    table.CheckConstraint("CK_PaymentChannel_provider_code", "\"provider_code\" IN ('PAYOS')");
                    table.CheckConstraint("CK_PaymentChannel_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "TenantPaymentConfiguration",
                columns: table => new
                {
                    tenant_payment_configuration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    destination_reference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    destination_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    payment_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    secret_reference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    verification_method = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPaymentConfiguration", x => x.tenant_payment_configuration_id);
                    table.CheckConstraint("CK_TenantPaymentConfiguration_destination_type", "\"destination_type\" IN ('MERCHANT_ACCOUNT')");
                    table.CheckConstraint("CK_TenantPaymentConfiguration_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                    table.CheckConstraint("CK_TenantPaymentConfiguration_verification_method", "\"verification_method\" IN ('WEBHOOK', 'PROVIDER_API')");
                    table.ForeignKey(
                        name: "FK_TenantPaymentConfiguration_PaymentChannel_payment_channel_id",
                        column: x => x.payment_channel_id,
                        principalTable: "PaymentChannel",
                        principalColumn: "payment_channel_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MerchantCredential",
                columns: table => new
                {
                    merchant_credential_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    credential_ciphertext = table.Column<byte[]>(type: "bytea", nullable: false),
                    credential_key_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    is_current = table.Column<bool>(type: "boolean", nullable: false),
                    merchant_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    payment_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    scope_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tenant_payment_configuration_id = table.Column<Guid>(type: "uuid", nullable: true)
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
                name: "IX_PaymentIntent_tenant_payment_configuration_id",
                table: "PaymentIntent",
                column: "tenant_payment_configuration_id");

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

            migrationBuilder.CreateIndex(
                name: "IX_PaymentChannel_code",
                table: "PaymentChannel",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfiguration_payment_channel_id",
                table: "TenantPaymentConfiguration",
                column: "payment_channel_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfiguration_tenant_id_payment_channel_id",
                table: "TenantPaymentConfiguration",
                columns: new[] { "tenant_id", "payment_channel_id" },
                unique: true,
                filter: "\"is_default\" = TRUE AND \"status\" = 'ACTIVE'");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfiguration_tenant_id_payment_channel_id_sta~",
                table: "TenantPaymentConfiguration",
                columns: new[] { "tenant_id", "payment_channel_id", "status" });

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentIntent_MerchantCredential_merchant_credential_id",
                table: "PaymentIntent",
                column: "merchant_credential_id",
                principalTable: "MerchantCredential",
                principalColumn: "merchant_credential_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentIntent_PaymentChannel_payment_channel_id",
                table: "PaymentIntent",
                column: "payment_channel_id",
                principalTable: "PaymentChannel",
                principalColumn: "payment_channel_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentIntent_TenantPaymentConfiguration_tenant_payment_con~",
                table: "PaymentIntent",
                column: "tenant_payment_configuration_id",
                principalTable: "TenantPaymentConfiguration",
                principalColumn: "tenant_payment_configuration_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTransaction_PaymentChannel_payment_channel_id",
                table: "PaymentTransaction",
                column: "payment_channel_id",
                principalTable: "PaymentChannel",
                principalColumn: "payment_channel_id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
