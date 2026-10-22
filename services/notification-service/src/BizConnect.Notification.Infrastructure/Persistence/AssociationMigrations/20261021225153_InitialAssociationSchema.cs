using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.AssociationMigrations
{
    /// <inheritdoc />
    /// <summary>Association schema of notification: notifications, recipients and delivery attempts; platform-wide tables
    /// stay in public and are referenced there. Applied to each t_&lt;tenant&gt; schema with its own history table.</summary>
    public partial class InitialAssociationSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "notification",
                columns: table => new
                {
                    notification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notification_topic_id = table.Column<Guid>(type: "uuid", nullable: false),
                    template_code = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    body = table.Column<string>(type: "text", nullable: true),
                    source_service = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    source_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_object_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    source_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification", x => x.notification_id);
                    table.CheckConstraint("ck_notification_sourceservice_text", "length(btrim(source_service)) > 0");
                    table.ForeignKey(
                        name: "FK_notification_notification_topic_notification_topic_id",
                        column: x => x.notification_topic_id,
                        principalSchema: "public",
                        principalTable: "notification_topic",
                        principalColumn: "notification_topic_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notification_recipient",
                columns: table => new
                {
                    notification_recipient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    in_app_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_recipient", x => x.notification_recipient_id);
                    table.CheckConstraint("ck_notification_recipient_in_app_status", "in_app_status IN ('UNREAD','READ','ARCHIVED')");
                    table.CheckConstraint("ck_notification_recipient_read_time", "(read_at IS NULL OR read_at >= created_at) AND (in_app_status <> 'UNREAD' OR read_at IS NULL)");
                    table.ForeignKey(
                        name: "FK_notification_recipient_notification_notification_id",
                        column: x => x.notification_id,
                        principalTable: "notification",
                        principalColumn: "notification_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "delivery_attempt",
                columns: table => new
                {
                    delivery_attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notification_recipient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notification_provider_id = table.Column<Guid>(type: "uuid", nullable: true),
                    attempt_no = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    attempted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    delivered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_delivery_attempt", x => x.delivery_attempt_id);
                    table.CheckConstraint("ck_delivery_attempt_channel", "channel IN ('IN_APP','EMAIL','PUSH')");
                    table.CheckConstraint("ck_delivery_attempt_provider", "(channel = 'IN_APP' AND notification_provider_id IS NULL) OR (channel IN ('EMAIL','PUSH') AND notification_provider_id IS NOT NULL)");
                    table.CheckConstraint("ck_delivery_attempt_sequence_time", "attempt_no > 0 AND (delivered_at IS NULL OR delivered_at >= attempted_at)");
                    table.CheckConstraint("ck_delivery_attempt_status", "status IN ('PENDING','SENT','DELIVERED','FAILED','BOUNCED')");
                    table.ForeignKey(
                        name: "FK_delivery_attempt_notification_provider_notification_provide~",
                        column: x => x.notification_provider_id,
                        principalSchema: "public",
                        principalTable: "notification_provider",
                        principalColumn: "notification_provider_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_delivery_attempt_notification_recipient_notification_recipi~",
                        column: x => x.notification_recipient_id,
                        principalTable: "notification_recipient",
                        principalColumn: "notification_recipient_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_delivery_attempt_notification_provider_id",
                table: "delivery_attempt",
                column: "notification_provider_id");

            migrationBuilder.CreateIndex(
                name: "IX_delivery_attempt_notification_recipient_id_channel_attempt_~",
                table: "delivery_attempt",
                columns: new[] { "notification_recipient_id", "channel", "attempt_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_delivery_attempt_status_attempted_at",
                table: "delivery_attempt",
                columns: new[] { "status", "attempted_at" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_notification_topic_id",
                table: "notification",
                column: "notification_topic_id");

            migrationBuilder.CreateIndex(
                name: "IX_notification_source_service_source_event_id",
                table: "notification",
                columns: new[] { "source_service", "source_event_id" },
                unique: true,
                filter: "source_event_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_notification_tenant_id_created_at",
                table: "notification",
                columns: new[] { "tenant_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_recipient_account_id_in_app_status",
                table: "notification_recipient",
                columns: new[] { "account_id", "in_app_status" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_recipient_notification_id_account_id",
                table: "notification_recipient",
                columns: new[] { "notification_id", "account_id" },
                unique: true);

            // Row-level security inside the association schema too (defence in depth; same block as public).
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    item record;
                    predicate text;
                BEGIN
                    FOR item IN
                        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
                        FROM information_schema.columns c
                        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
                        ORDER BY c.table_name
                    LOOP
                        predicate := format($f$coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR %I = nullif(current_setting('app.tenant_id', true), '')::uuid$f$, item.column_name)
                            || CASE WHEN item.nullable THEN format($f$ OR %I IS NULL$f$, item.column_name) ELSE '' END;
                        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', item.table_name);
                        EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY', item.table_name);
                        EXECUTE format('DROP POLICY IF EXISTS bizconnect_tenant_isolation ON %I', item.table_name);
                        EXECUTE format('CREATE POLICY bizconnect_tenant_isolation ON %I USING (%s) WITH CHECK (%s)', item.table_name, predicate, predicate);
                    END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "delivery_attempt");

            migrationBuilder.DropTable(
                name: "notification_recipient");

            migrationBuilder.DropTable(
                name: "notification");
        }
    }
}
