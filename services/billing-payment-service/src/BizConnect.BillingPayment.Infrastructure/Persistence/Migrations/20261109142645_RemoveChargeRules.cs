using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveChargeRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChargeRule");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChargeRule",
                columns: table => new
                {
                    charge_rule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    billing_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    charge_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    source_ref_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChargeRule", x => x.charge_rule_id);
                    table.CheckConstraint("CK_ChargeRule_amount", "\"amount\" > 0");
                    table.CheckConstraint("CK_ChargeRule_billing_cycle", "\"billing_cycle\" IN ('ONE_TIME', 'MONTHLY', 'YEARLY', 'TERM')");
                    table.CheckConstraint("CK_ChargeRule_charge_type", "\"charge_type\" IN ('MEMBERSHIP_FEE', 'EVENT_FEE')");
                    table.CheckConstraint("CK_ChargeRule_effective_period", "\"effective_to\" IS NULL OR \"effective_to\" > \"effective_from\"");
                    table.CheckConstraint("CK_ChargeRule_payable_amount", "amount BETWEEN 1000 AND 50000000 AND amount = round(amount,0)");
                    table.CheckConstraint("CK_ChargeRule_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChargeRule_tenant_id_charge_type_source_ref_id_effective_fr~",
                table: "ChargeRule",
                columns: new[] { "tenant_id", "charge_type", "source_ref_id", "effective_from" });
        }
    }
}
