using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    /// <summary>Platform-wide tables become schema-qualified (a no-op move within public) so association sessions reach
    /// them; adds the registry of association schemas. No data changes.</summary>
    public partial class QualifySharedTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "public");

            // Registry of association schemas (outside the EF model; read on its own pool).
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS public.notification_tenant_schemas (
                    tenant_id uuid PRIMARY KEY,
                    schema_name varchar(34) NOT NULL UNIQUE,
                    status varchar(20) NOT NULL,
                    applied_migrations integer NOT NULL DEFAULT 0,
                    failure_code varchar(64),
                    created_at timestamptz NOT NULL,
                    updated_at timestamptz NOT NULL,
                    CONSTRAINT ck_notification_tenant_schema_name CHECK (schema_name = 't_' || replace(tenant_id::text, '-', '')),
                    CONSTRAINT ck_notification_tenant_schema_status CHECK (status IN ('PROVISIONING', 'READY', 'FAILED')),
                    CONSTRAINT ck_notification_tenant_schema_migrations CHECK (applied_migrations >= 0)
                );
                """);

            migrationBuilder.RenameTable(
                name: "outbox_message",
                newName: "outbox_message",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "notification_topic",
                newName: "notification_topic",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "notification_template_version",
                newName: "notification_template_version",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "notification_template",
                newName: "notification_template",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "notification_provider",
                newName: "notification_provider",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "notification_preference",
                newName: "notification_preference",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "fcm_configuration",
                newName: "fcm_configuration",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "email_configuration",
                newName: "email_configuration",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "device_token",
                newName: "device_token",
                newSchema: "public");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE IF EXISTS public.notification_tenant_schemas;");

            migrationBuilder.RenameTable(
                name: "outbox_message",
                schema: "public",
                newName: "outbox_message");

            migrationBuilder.RenameTable(
                name: "notification_topic",
                schema: "public",
                newName: "notification_topic");

            migrationBuilder.RenameTable(
                name: "notification_template_version",
                schema: "public",
                newName: "notification_template_version");

            migrationBuilder.RenameTable(
                name: "notification_template",
                schema: "public",
                newName: "notification_template");

            migrationBuilder.RenameTable(
                name: "notification_provider",
                schema: "public",
                newName: "notification_provider");

            migrationBuilder.RenameTable(
                name: "notification_preference",
                schema: "public",
                newName: "notification_preference");

            migrationBuilder.RenameTable(
                name: "fcm_configuration",
                schema: "public",
                newName: "fcm_configuration");

            migrationBuilder.RenameTable(
                name: "email_configuration",
                schema: "public",
                newName: "email_configuration");

            migrationBuilder.RenameTable(
                name: "device_token",
                schema: "public",
                newName: "device_token");
        }
    }
}
