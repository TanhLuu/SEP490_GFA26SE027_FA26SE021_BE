using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialInsightsAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditEvent",
                columns: table => new
                {
                    audit_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    action = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    actor_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    result = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ip_address = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    correlation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    metadata = table.Column<string>(type: "jsonb", nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ingested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEvent", x => x.audit_event_id);
                    table.CheckConstraint("ck_audit_action", "btrim(action) <> '' AND btrim(resource_type) <> ''");
                    table.CheckConstraint("ck_audit_actor", "actor_type IN ('ACCOUNT','SYSTEM','PROVIDER')");
                    table.CheckConstraint("ck_audit_category", "category IN ('SECURITY','BUSINESS','ADMIN','PAYMENT','PRIVILEGED_ACCESS')");
                    table.CheckConstraint("ck_audit_result", "result IN ('SUCCESS','FAILURE','DENIED')");
                });

            migrationBuilder.CreateTable(
                name: "AuditExportJob",
                columns: table => new
                {
                    audit_export_job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    filter_json = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    object_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditExportJob", x => x.audit_export_job_id);
                    table.CheckConstraint("ck_audit_export_ready", "status <> 'READY' OR (object_key IS NOT NULL AND completed_at IS NOT NULL AND expires_at IS NOT NULL AND expires_at > completed_at)");
                    table.CheckConstraint("ck_audit_export_status", "status IN ('QUEUED','PROCESSING','READY','FAILED','EXPIRED')");
                });

            migrationBuilder.CreateTable(
                name: "EngagementRiskProjection",
                columns: table => new
                {
                    engagement_risk_projection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: true),
                    score = table.Column<decimal>(type: "numeric(10,4)", precision: 10, scale: 4, nullable: false),
                    risk_level = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    explanation_summary = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: true),
                    source_calculated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EngagementRiskProjection", x => x.engagement_risk_projection_id);
                    table.CheckConstraint("ck_risk_level", "risk_level IN ('LOW','MEDIUM','HIGH')");
                });

            migrationBuilder.CreateTable(
                name: "InboxMessage",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    producer_service = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    aggregate_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessage", x => x.event_id);
                    table.CheckConstraint("ck_inbox_retry", "retry_count >= 0 AND payload_version >= 1");
                    table.CheckConstraint("ck_inbox_status", "status IN ('PENDING','PROCESSED','FAILED')");
                });

            migrationBuilder.CreateTable(
                name: "MetricDefinition",
                columns: table => new
                {
                    metric_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    domain = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    unit = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: true),
                    status = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MetricDefinition", x => x.metric_definition_id);
                    table.CheckConstraint("ck_metric_domain", "domain IN ('MEMBERSHIP','EVENT','NETWORKING','PAYMENT','CONTENT','PLATFORM')");
                    table.CheckConstraint("ck_metric_status", "status IN ('ACTIVE','INACTIVE')");
                    table.CheckConstraint("ck_metric_unit", "unit IN ('COUNT','PERCENT','AMOUNT','SCORE')");
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessage",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    aggregate_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessage", x => x.event_id);
                    table.CheckConstraint("ck_outbox_retry", "retry_count >= 0 AND payload_version >= 1");
                    table.CheckConstraint("ck_outbox_status", "status IN ('PENDING','PUBLISHED','FAILED')");
                });

            migrationBuilder.CreateTable(
                name: "ReportExportJob",
                columns: table => new
                {
                    report_export_job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_code = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    filter_json = table.Column<string>(type: "jsonb", nullable: false),
                    format = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    object_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    checksum_sha256 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportExportJob", x => x.report_export_job_id);
                    table.CheckConstraint("ck_report_format", "format IN ('CSV','XLSX','PDF')");
                    table.CheckConstraint("ck_report_ready", "status <> 'READY' OR (object_key IS NOT NULL AND checksum_sha256 IS NOT NULL AND checksum_sha256 ~ '^[0-9a-f]{64}$' AND completed_at IS NOT NULL AND expires_at IS NOT NULL AND expires_at > completed_at)");
                    table.CheckConstraint("ck_report_status", "status IN ('QUEUED','PROCESSING','READY','FAILED','EXPIRED')");
                });

            migrationBuilder.CreateTable(
                name: "MetricSnapshot",
                columns: table => new
                {
                    metric_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    metric_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    dimension_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    dimension_id = table.Column<Guid>(type: "uuid", nullable: true),
                    dimension_label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    period_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    numeric_value = table.Column<decimal>(type: "numeric(24,6)", precision: 24, scale: 6, nullable: false),
                    currency = table.Column<string>(type: "char(3)", nullable: true),
                    captured_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MetricSnapshot", x => x.metric_snapshot_id);
                    table.CheckConstraint("ck_snapshot_currency", "currency IS NULL OR currency ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_snapshot_dimension", "dimension_type IN ('NONE','TIER','INDUSTRY','UNIT','EVENT_TYPE','OTHER') AND ((dimension_type = 'NONE' AND dimension_id IS NULL) OR (dimension_type <> 'NONE' AND dimension_id IS NOT NULL))");
                    table.CheckConstraint("ck_snapshot_period", "period_start < period_end");
                    table.ForeignKey(
                        name: "FK_MetricSnapshot_MetricDefinition_metric_definition_id",
                        column: x => x.metric_definition_id,
                        principalTable: "MetricDefinition",
                        principalColumn: "metric_definition_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_category_occurred_at",
                table: "AuditEvent",
                columns: new[] { "category", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_correlation_id",
                table: "AuditEvent",
                column: "correlation_id");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_resource_type_resource_id_occurred_at",
                table: "AuditEvent",
                columns: new[] { "resource_type", "resource_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_tenant_id_occurred_at",
                table: "AuditEvent",
                columns: new[] { "tenant_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditExportJob_status",
                table: "AuditExportJob",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_AuditExportJob_tenant_id_requested_by_account_id_requested_~",
                table: "AuditExportJob",
                columns: new[] { "tenant_id", "requested_by_account_id", "requested_at" });

            migrationBuilder.CreateIndex(
                name: "IX_EngagementRiskProjection_tenant_id_company_id",
                table: "EngagementRiskProjection",
                columns: new[] { "tenant_id", "company_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessage_producer_service_occurred_at",
                table: "InboxMessage",
                columns: new[] { "producer_service", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_MetricDefinition_code",
                table: "MetricDefinition",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MetricSnapshot_metric_definition_id_tenant_id_dimension_typ~",
                table: "MetricSnapshot",
                columns: new[] { "metric_definition_id", "tenant_id", "dimension_type", "dimension_id", "period_start", "period_end", "currency" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_MetricSnapshot_tenant_id_period_start_period_end",
                table: "MetricSnapshot",
                columns: new[] { "tenant_id", "period_start", "period_end" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_status_occurred_at",
                table: "OutboxMessage",
                columns: new[] { "status", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportExportJob_status",
                table: "ReportExportJob",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_ReportExportJob_tenant_id_requested_by_account_id_requested~",
                table: "ReportExportJob",
                columns: new[] { "tenant_id", "requested_by_account_id", "requested_at" });
            migrationBuilder.Sql(@"CREATE FUNCTION insights_audit_append_only() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN RAISE EXCEPTION 'Audit evidence is append-only' USING ERRCODE = '55000'; END $$;
                CREATE TRIGGER audit_event_no_update_delete BEFORE UPDATE OR DELETE ON ""AuditEvent""
                FOR EACH ROW EXECUTE FUNCTION insights_audit_append_only();
                CREATE TRIGGER audit_event_no_truncate BEFORE TRUNCATE ON ""AuditEvent""
                FOR EACH STATEMENT EXECUTE FUNCTION insights_audit_append_only();");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DROP TRIGGER audit_event_no_update_delete ON ""AuditEvent"";
                DROP TRIGGER audit_event_no_truncate ON ""AuditEvent"";
                DROP FUNCTION insights_audit_append_only();");
            migrationBuilder.DropTable(
                name: "AuditEvent");

            migrationBuilder.DropTable(
                name: "AuditExportJob");

            migrationBuilder.DropTable(
                name: "EngagementRiskProjection");

            migrationBuilder.DropTable(
                name: "InboxMessage");

            migrationBuilder.DropTable(
                name: "MetricSnapshot");

            migrationBuilder.DropTable(
                name: "OutboxMessage");

            migrationBuilder.DropTable(
                name: "ReportExportJob");

            migrationBuilder.DropTable(
                name: "MetricDefinition");
        }
    }
}
