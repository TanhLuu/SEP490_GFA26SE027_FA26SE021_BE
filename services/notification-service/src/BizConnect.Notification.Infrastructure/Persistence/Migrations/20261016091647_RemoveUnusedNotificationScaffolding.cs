using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnusedNotificationScaffolding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Refuse to discard unexpected history on other installations.
            migrationBuilder.Sql("""
                LOCK TABLE inbox_message, notification_schedule, delivery_attempt IN ACCESS EXCLUSIVE MODE;
                DO $cleanup$
                BEGIN
                    IF EXISTS (SELECT 1 FROM inbox_message UNION ALL SELECT 1 FROM notification_schedule WHERE notification_schedule_id <> '24ece468-bac9-51ef-affb-92a84ac71fd4'::uuid OR status <> 'CANCELLED' UNION ALL SELECT 1 FROM delivery_attempt WHERE provider_message_id IS NOT NULL) THEN
                        RAISE EXCEPTION 'Cleanup stopped: retired storage contains data requiring explicit review and archival';
                    END IF;
                END $cleanup$;
                """);

            migrationBuilder.DropTable(
                name: "inbox_message");

            migrationBuilder.DropTable(
                name: "notification_schedule");

            migrationBuilder.DropColumn(
                name: "provider_message_id",
                table: "delivery_attempt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "provider_message_id",
                table: "delivery_attempt",
                type: "character varying(180)",
                maxLength: 180,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "inbox_message",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    aggregate_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    event_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    last_error = table.Column<string>(type: "text", nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    payload = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    producer_service = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_message", x => x.event_id);
                    table.CheckConstraint("ck_inbox_message_eventtype_text", "length(btrim(event_type)) > 0");
                    table.CheckConstraint("ck_inbox_message_payload", "payload_version > 0 AND retry_count >= 0 AND jsonb_typeof(payload) = 'object'");
                    table.CheckConstraint("ck_inbox_message_producerservice_text", "length(btrim(producer_service)) > 0");
                    table.CheckConstraint("ck_inbox_message_status", "status IN ('PENDING','PROCESSED','FAILED')");
                    table.CheckConstraint("ck_inbox_message_time", "processed_at IS NULL OR processed_at >= received_at");
                });

            migrationBuilder.CreateTable(
                name: "notification_schedule",
                columns: table => new
                {
                    notification_schedule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    scheduled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    source_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_object_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    topic_code = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_schedule", x => x.notification_schedule_id);
                    table.CheckConstraint("ck_notification_schedule_sourceobjecttype_text", "length(btrim(source_object_type)) > 0");
                    table.CheckConstraint("ck_notification_schedule_status", "status IN ('SCHEDULED','TRIGGERED','CANCELLED')");
                    table.CheckConstraint("ck_notification_schedule_time", "scheduled_at >= created_at");
                    table.CheckConstraint("ck_notification_schedule_topiccode_text", "length(btrim(topic_code)) > 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_inbox_message_status_received_at",
                table: "inbox_message",
                columns: new[] { "status", "received_at" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_schedule_status_scheduled_at",
                table: "notification_schedule",
                columns: new[] { "status", "scheduled_at" });
        }
    }
}
