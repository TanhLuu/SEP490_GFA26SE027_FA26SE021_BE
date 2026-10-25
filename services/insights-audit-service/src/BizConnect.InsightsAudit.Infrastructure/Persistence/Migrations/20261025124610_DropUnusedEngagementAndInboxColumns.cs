using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropUnusedEngagementAndInboxColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Stale model-only constraints: their columns were dropped by TrimPlatformReporting, so the database
            // no longer has them. IF EXISTS keeps this migration valid for every database state.
            migrationBuilder.Sql("ALTER TABLE \"MetricDefinition\" DROP CONSTRAINT IF EXISTS ck_metric_domain;");
            migrationBuilder.Sql("ALTER TABLE \"MetricDefinition\" DROP CONSTRAINT IF EXISTS ck_metric_status;");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inbox_retry",
                table: "InboxMessage");

            migrationBuilder.DropCheckConstraint(
                name: "ck_engagement_ml_probability",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "last_error",
                table: "InboxMessage");

            migrationBuilder.DropColumn(
                name: "retry_count",
                table: "InboxMessage");

            migrationBuilder.DropColumn(
                name: "available_points",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "contributions",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "explanation_summary",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "high_risk_notified_at",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "ml_model_version",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "ml_status",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "policy_version",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "renewal_status",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "risk_probability",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "window_days",
                table: "EngagementRiskProjection");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inbox_payload_version",
                table: "InboxMessage",
                sql: "payload_version >= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_inbox_payload_version",
                table: "InboxMessage");

            migrationBuilder.AddColumn<string>(
                name: "last_error",
                table: "InboxMessage",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "retry_count",
                table: "InboxMessage",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "available_points",
                table: "EngagementRiskProjection",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "contributions",
                table: "EngagementRiskProjection",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "explanation_summary",
                table: "EngagementRiskProjection",
                type: "character varying(3000)",
                maxLength: 3000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "high_risk_notified_at",
                table: "EngagementRiskProjection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ml_model_version",
                table: "EngagementRiskProjection",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ml_status",
                table: "EngagementRiskProjection",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "policy_version",
                table: "EngagementRiskProjection",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "renewal_status",
                table: "EngagementRiskProjection",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "NONE");

            migrationBuilder.AddColumn<decimal>(
                name: "risk_probability",
                table: "EngagementRiskProjection",
                type: "numeric(9,8)",
                precision: 9,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "EngagementRiskProjection",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<int>(
                name: "window_days",
                table: "EngagementRiskProjection",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_inbox_retry",
                table: "InboxMessage",
                sql: "retry_count >= 0 AND payload_version >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_engagement_ml_probability",
                table: "EngagementRiskProjection",
                sql: "(risk_probability IS NULL AND ml_model_version IS NULL AND (ml_status IS NULL OR ml_status IN ('RULES_ONLY','MODEL_UNAVAILABLE','INSUFFICIENT_DATA'))) OR (risk_probability IS NOT NULL AND risk_probability BETWEEN 0 AND 1 AND ml_model_version IS NOT NULL AND btrim(ml_model_version) <> '' AND ml_status IS NOT NULL AND ml_status IN ('PREDICTED','DEMO_PREDICTED'))");
        }
    }
}
