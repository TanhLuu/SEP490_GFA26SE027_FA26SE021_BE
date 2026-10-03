using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialNotificationBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "device_token",
                columns: table => new
                {
                    device_token_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    token_ciphertext = table.Column<byte[]>(type: "bytea", nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_device_token", x => x.device_token_id);
                    table.CheckConstraint("ck_device_token_platform", "platform IN ('ANDROID','IOS','WEB')");
                    table.CheckConstraint("ck_device_token_secret_storage", "octet_length(token_hash) = 32 AND octet_length(token_ciphertext) >= 29");
                    table.CheckConstraint("ck_device_token_status", "status IN ('ACTIVE','INVALID','REVOKED')");
                    table.CheckConstraint("ck_device_token_time", "last_seen_at >= created_at");
                });

            migrationBuilder.CreateTable(
                name: "inbox_message",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    producer_service = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    aggregate_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "text", nullable: true)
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
                name: "notification_provider",
                columns: table => new
                {
                    notification_provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_provider", x => x.notification_provider_id);
                    table.CheckConstraint("ck_notification_provider_channel", "channel IN ('IN_APP','EMAIL','PUSH')");
                    table.CheckConstraint("ck_notification_provider_delivery_channel", "channel IN ('EMAIL','PUSH')");
                    table.CheckConstraint("ck_notification_provider_name_text", "length(btrim(name)) > 0");
                    table.CheckConstraint("ck_notification_provider_providercode_text", "length(btrim(provider_code)) > 0");
                    table.CheckConstraint("ck_notification_provider_status", "status IN ('ACTIVE','INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "notification_schedule",
                columns: table => new
                {
                    notification_schedule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    topic_code = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_object_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    source_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheduled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_schedule", x => x.notification_schedule_id);
                    table.CheckConstraint("ck_notification_schedule_sourceobjecttype_text", "length(btrim(source_object_type)) > 0");
                    table.CheckConstraint("ck_notification_schedule_status", "status IN ('SCHEDULED','TRIGGERED','CANCELLED')");
                    table.CheckConstraint("ck_notification_schedule_time", "scheduled_at >= created_at");
                    table.CheckConstraint("ck_notification_schedule_topiccode_text", "length(btrim(topic_code)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "notification_topic",
                columns: table => new
                {
                    notification_topic_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    is_mandatory = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_topic", x => x.notification_topic_id);
                    table.CheckConstraint("ck_notification_topic_code_text", "length(btrim(code)) > 0");
                    table.CheckConstraint("ck_notification_topic_name_text", "length(btrim(name)) > 0");
                    table.CheckConstraint("ck_notification_topic_status", "status IN ('ACTIVE','INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "outbox_message",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    aggregate_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_message", x => x.event_id);
                    table.CheckConstraint("ck_outbox_message_eventtype_text", "length(btrim(event_type)) > 0");
                    table.CheckConstraint("ck_outbox_message_payload", "payload_version > 0 AND retry_count >= 0 AND jsonb_typeof(payload) = 'object'");
                    table.CheckConstraint("ck_outbox_message_status", "status IN ('PENDING','PUBLISHED','FAILED')");
                    table.CheckConstraint("ck_outbox_message_time", "published_at IS NULL OR published_at >= occurred_at");
                });

            migrationBuilder.CreateTable(
                name: "email_configuration",
                columns: table => new
                {
                    email_configuration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notification_provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    smtp_host = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    smtp_port = table.Column<int>(type: "integer", nullable: false),
                    security_mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    auth_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    username = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    credential_ciphertext = table.Column<byte[]>(type: "bytea", nullable: true),
                    credential_key_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    from_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    from_display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    reply_to_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_email_configuration", x => x.email_configuration_id);
                    table.CheckConstraint("ck_email_configuration_active", "status <> 'ACTIVE' OR (is_default AND (auth_type = 'NONE' OR (username IS NOT NULL AND credential_ciphertext IS NOT NULL)))");
                    table.CheckConstraint("ck_email_configuration_auth", "auth_type <> 'NONE' OR (username IS NULL AND credential_ciphertext IS NULL)");
                    table.CheckConstraint("ck_email_configuration_auth_type", "auth_type IN ('NONE','USER_PASSWORD','APP_PASSWORD','OAUTH2')");
                    table.CheckConstraint("ck_email_configuration_credential", "(credential_ciphertext IS NULL AND credential_key_version IS NULL) OR (credential_ciphertext IS NOT NULL AND octet_length(credential_ciphertext) >= 29 AND credential_key_version IS NOT NULL)");
                    table.CheckConstraint("ck_email_configuration_fromdisplayname_text", "length(btrim(from_display_name)) > 0");
                    table.CheckConstraint("ck_email_configuration_fromemail_text", "length(btrim(from_email)) > 0");
                    table.CheckConstraint("ck_email_configuration_port", "smtp_port BETWEEN 1 AND 65535");
                    table.CheckConstraint("ck_email_configuration_security_mode", "security_mode IN ('NONE','SSL_TLS','STARTTLS')");
                    table.CheckConstraint("ck_email_configuration_smtphost_text", "length(btrim(smtp_host)) > 0");
                    table.CheckConstraint("ck_email_configuration_status", "status IN ('ACTIVE','INACTIVE')");
                    table.CheckConstraint("ck_email_configuration_version_time", "version >= 0 AND updated_at >= created_at");
                    table.ForeignKey(
                        name: "FK_email_configuration_notification_provider_notification_prov~",
                        column: x => x.notification_provider_id,
                        principalTable: "notification_provider",
                        principalColumn: "notification_provider_id",
                        onDelete: ReferentialAction.Restrict);
                });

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
                        principalTable: "notification_topic",
                        principalColumn: "notification_topic_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notification_preference",
                columns: table => new
                {
                    notification_preference_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notification_topic_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_preference", x => x.notification_preference_id);
                    table.CheckConstraint("ck_notification_preference_channel", "channel IN ('IN_APP','EMAIL','PUSH')");
                    table.ForeignKey(
                        name: "FK_notification_preference_notification_topic_notification_top~",
                        column: x => x.notification_topic_id,
                        principalTable: "notification_topic",
                        principalColumn: "notification_topic_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notification_template",
                columns: table => new
                {
                    notification_template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notification_topic_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_template", x => x.notification_template_id);
                    table.CheckConstraint("ck_notification_template_code_text", "length(btrim(code)) > 0");
                    table.CheckConstraint("ck_notification_template_name_text", "length(btrim(name)) > 0");
                    table.CheckConstraint("ck_notification_template_status", "status IN ('ACTIVE','INACTIVE')");
                    table.ForeignKey(
                        name: "FK_notification_template_notification_topic_notification_topic~",
                        column: x => x.notification_topic_id,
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
                name: "notification_template_version",
                columns: table => new
                {
                    template_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notification_template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_no = table.Column<int>(type: "integer", nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    locale = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    subject_template = table.Column<string>(type: "text", nullable: true),
                    body_template = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_template_version", x => x.template_version_id);
                    table.CheckConstraint("ck_notification_template_version_body", "length(btrim(body_template)) > 0");
                    table.CheckConstraint("ck_notification_template_version_channel", "channel IN ('IN_APP','EMAIL','PUSH')");
                    table.CheckConstraint("ck_notification_template_version_locale", "locale ~ '^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$'");
                    table.CheckConstraint("ck_notification_template_version_locale_text", "length(btrim(locale)) > 0");
                    table.CheckConstraint("ck_notification_template_version_version", "version_no > 0");
                    table.ForeignKey(
                        name: "FK_notification_template_version_notification_template_notific~",
                        column: x => x.notification_template_id,
                        principalTable: "notification_template",
                        principalColumn: "notification_template_id",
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
                    provider_message_id = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: true),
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
                name: "IX_device_token_account_id_status",
                table: "device_token",
                columns: new[] { "account_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_device_token_token_hash",
                table: "device_token",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_email_configuration_notification_provider_id",
                table: "email_configuration",
                column: "notification_provider_id");

            migrationBuilder.CreateIndex(
                name: "IX_email_configuration_status_is_default",
                table: "email_configuration",
                columns: new[] { "status", "is_default" });

            migrationBuilder.CreateIndex(
                name: "ux_email_configuration_one_active",
                table: "email_configuration",
                column: "status",
                unique: true,
                filter: "status = 'ACTIVE'");

            migrationBuilder.CreateIndex(
                name: "IX_inbox_message_status_received_at",
                table: "inbox_message",
                columns: new[] { "status", "received_at" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_notification_topic_id",
                table: "notification",
                column: "notification_topic_id");

            migrationBuilder.CreateIndex(
                name: "IX_notification_source_service_source_event_id",
                table: "notification",
                columns: new[] { "source_service", "source_event_id" },
                filter: "source_event_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_notification_tenant_id_created_at",
                table: "notification",
                columns: new[] { "tenant_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_preference_account_id_notification_topic_id_ch~",
                table: "notification_preference",
                columns: new[] { "account_id", "notification_topic_id", "channel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notification_preference_notification_topic_id",
                table: "notification_preference",
                column: "notification_topic_id");

            migrationBuilder.CreateIndex(
                name: "IX_notification_provider_provider_code",
                table: "notification_provider",
                column: "provider_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notification_recipient_account_id_in_app_status",
                table: "notification_recipient",
                columns: new[] { "account_id", "in_app_status" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_recipient_notification_id_account_id",
                table: "notification_recipient",
                columns: new[] { "notification_id", "account_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notification_schedule_status_scheduled_at",
                table: "notification_schedule",
                columns: new[] { "status", "scheduled_at" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_template_code",
                table: "notification_template",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notification_template_notification_topic_id",
                table: "notification_template",
                column: "notification_topic_id");

            migrationBuilder.CreateIndex(
                name: "IX_notification_template_version_notification_template_id_vers~",
                table: "notification_template_version",
                columns: new[] { "notification_template_id", "version_no", "channel", "locale" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notification_topic_code",
                table: "notification_topic",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_outbox_message_status_occurred_at",
                table: "outbox_message",
                columns: new[] { "status", "occurred_at" });
            // CHECK constraints cannot inspect another row. Keep the approved FK fields while enforcing
            // EMAIL-only provider metadata for configurations, including later provider channel edits.
            migrationBuilder.Sql("""
                CREATE FUNCTION enforce_email_provider_channel() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE provider_channel text; referenced boolean;
                BEGIN
                  IF TG_TABLE_NAME = 'email_configuration' THEN
                    EXECUTE format('SELECT channel FROM %I.notification_provider WHERE notification_provider_id = $1', TG_TABLE_SCHEMA)
                      INTO provider_channel USING NEW.notification_provider_id;
                    IF provider_channel IS NOT NULL AND provider_channel <> 'EMAIL' THEN
                      RAISE EXCEPTION 'Email configuration requires EMAIL provider metadata' USING ERRCODE = '23514';
                    END IF;
                  ELSIF NEW.channel <> 'EMAIL' THEN
                    EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I.email_configuration WHERE notification_provider_id = $1)', TG_TABLE_SCHEMA)
                      INTO referenced USING NEW.notification_provider_id;
                    IF referenced THEN
                      RAISE EXCEPTION 'Referenced EMAIL provider channel cannot change' USING ERRCODE = '23514';
                    END IF;
                  END IF;
                  RETURN NEW;
                END $$;
                CREATE TRIGGER tr_email_provider_channel BEFORE INSERT OR UPDATE OF notification_provider_id ON email_configuration
                  FOR EACH ROW EXECUTE FUNCTION enforce_email_provider_channel();
                CREATE TRIGGER tr_provider_email_channel BEFORE UPDATE OF channel ON notification_provider
                  FOR EACH ROW EXECUTE FUNCTION enforce_email_provider_channel();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tr_email_provider_channel ON email_configuration;
                DROP TRIGGER tr_provider_email_channel ON notification_provider;
                DROP FUNCTION enforce_email_provider_channel();
                """);
            migrationBuilder.DropTable(
                name: "delivery_attempt");

            migrationBuilder.DropTable(
                name: "device_token");

            migrationBuilder.DropTable(
                name: "email_configuration");

            migrationBuilder.DropTable(
                name: "inbox_message");

            migrationBuilder.DropTable(
                name: "notification_preference");

            migrationBuilder.DropTable(
                name: "notification_schedule");

            migrationBuilder.DropTable(
                name: "notification_template_version");

            migrationBuilder.DropTable(
                name: "outbox_message");

            migrationBuilder.DropTable(
                name: "notification_recipient");

            migrationBuilder.DropTable(
                name: "notification_provider");

            migrationBuilder.DropTable(
                name: "notification_template");

            migrationBuilder.DropTable(
                name: "notification");

            migrationBuilder.DropTable(
                name: "notification_topic");
        }
    }
}
