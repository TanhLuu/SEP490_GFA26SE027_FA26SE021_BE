using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSubscriptionLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "cancel_at_period_end",
                table: "tenant_subscriptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "cancellation_reason",
                table: "tenant_subscriptions",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cancelled_at",
                table: "tenant_subscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "operation",
                table: "tenant_subscriptions",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "INITIAL");

            migrationBuilder.CreateIndex(
                name: "ux_tenant_subscriptions_invoice",
                table: "tenant_subscriptions",
                column: "billing_invoice_id",
                unique: true,
                filter: "billing_invoice_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_tenant_subscriptions_pending",
                table: "tenant_subscriptions",
                column: "tenant_id",
                unique: true,
                filter: "status = 'PENDING_PAYMENT'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_tenant_subscriptions_invoice",
                table: "tenant_subscriptions");

            migrationBuilder.DropIndex(
                name: "ux_tenant_subscriptions_pending",
                table: "tenant_subscriptions");

            migrationBuilder.DropColumn(
                name: "cancel_at_period_end",
                table: "tenant_subscriptions");

            migrationBuilder.DropColumn(
                name: "cancellation_reason",
                table: "tenant_subscriptions");

            migrationBuilder.DropColumn(
                name: "cancelled_at",
                table: "tenant_subscriptions");

            migrationBuilder.DropColumn(
                name: "operation",
                table: "tenant_subscriptions");
        }
    }
}
