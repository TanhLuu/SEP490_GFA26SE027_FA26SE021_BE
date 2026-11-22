using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEnumCheckConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_tenants_status_enum",
                table: "tenants",
                sql: "\"status\" IN ('PENDING', 'PROVISIONING', 'ACTIVE', 'SUSPENDED', 'CLOSING', 'CLOSED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_subscriptions_operation_enum",
                table: "tenant_subscriptions",
                sql: "\"operation\" IN ('INITIAL', 'RENEW', 'CHANGE_PLAN')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_subscriptions_status_enum",
                table: "tenant_subscriptions",
                sql: "\"status\" IN ('PENDING_PAYMENT', 'ACTIVE', 'PAST_DUE', 'SUSPENDED', 'CANCELLED', 'EXPIRED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_status_history_from_status_enum",
                table: "tenant_status_history",
                sql: "\"from_status\" IN ('PENDING', 'PROVISIONING', 'ACTIVE', 'SUSPENDED', 'CLOSING', 'CLOSED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_status_history_to_status_enum",
                table: "tenant_status_history",
                sql: "\"to_status\" IN ('PENDING', 'PROVISIONING', 'ACTIVE', 'SUSPENDED', 'CLOSING', 'CLOSED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_platform_plans_status_enum",
                table: "platform_plans",
                sql: "\"status\" IN ('ACTIVE', 'INACTIVE')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_outbox_messages_status_enum",
                table: "outbox_messages",
                sql: "\"status\" IN ('PENDING', 'PUBLISHED', 'FAILED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inbox_messages_status_enum",
                table: "inbox_messages",
                sql: "\"status\" IN ('PENDING', 'PROCESSED', 'FAILED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_feature_definitions_status_enum",
                table: "feature_definitions",
                sql: "\"status\" IN ('ACTIVE', 'INACTIVE')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_association_registrations_status_enum",
                table: "association_registrations",
                sql: "\"status\" IN ('PENDING_CREATION', 'ESTABLISHED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tenants_status_enum",
                table: "tenants");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_subscriptions_operation_enum",
                table: "tenant_subscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_subscriptions_status_enum",
                table: "tenant_subscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_status_history_from_status_enum",
                table: "tenant_status_history");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_status_history_to_status_enum",
                table: "tenant_status_history");

            migrationBuilder.DropCheckConstraint(
                name: "ck_platform_plans_status_enum",
                table: "platform_plans");

            migrationBuilder.DropCheckConstraint(
                name: "ck_outbox_messages_status_enum",
                table: "outbox_messages");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inbox_messages_status_enum",
                table: "inbox_messages");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feature_definitions_status_enum",
                table: "feature_definitions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_association_registrations_status_enum",
                table: "association_registrations");
        }
    }
}
