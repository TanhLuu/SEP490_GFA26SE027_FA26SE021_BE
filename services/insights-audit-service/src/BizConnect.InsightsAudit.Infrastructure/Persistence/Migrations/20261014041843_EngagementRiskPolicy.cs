using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EngagementRiskPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "contributions",
                table: "EngagementRiskProjection",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "high_risk_notified_at",
                table: "EngagementRiskProjection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "policy_version",
                table: "EngagementRiskProjection",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "window_days",
                table: "EngagementRiskProjection",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EngagementRiskPolicy",
                columns: table => new
                {
                    engagement_risk_policy_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    window_days = table.Column<int>(type: "integer", nullable: false),
                    base_score = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    low_threshold = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    medium_threshold = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    expiring_within_days = table.Column<int>(type: "integer", nullable: false),
                    auto_analysis_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    analysis_interval_hours = table.Column<int>(type: "integer", nullable: false),
                    notify_on_high_risk = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    updated_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EngagementRiskPolicy", x => x.engagement_risk_policy_id);
                    table.CheckConstraint("ck_policy_interval", "analysis_interval_hours BETWEEN 1 AND 8760");
                    table.CheckConstraint("ck_policy_scores", "base_score BETWEEN 0 AND 100 AND low_threshold BETWEEN 0 AND 100 AND medium_threshold BETWEEN 0 AND low_threshold");
                    table.CheckConstraint("ck_policy_window", "window_days BETWEEN 1 AND 366 AND expiring_within_days BETWEEN 0 AND 366");
                });

            migrationBuilder.CreateTable(
                name: "EngagementSignalDefinition",
                columns: table => new
                {
                    engagement_signal_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    source_service = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EngagementSignalDefinition", x => x.engagement_signal_definition_id);
                    table.UniqueConstraint("AK_EngagementSignalDefinition_code", x => x.code);
                    table.CheckConstraint("ck_signal_code", "code ~ '^[A-Z][A-Z0-9_]{1,63}$'");
                    table.CheckConstraint("ck_signal_direction", "direction IN ('POSITIVE','NEGATIVE')");
                    table.CheckConstraint("ck_signal_source", "source_service IN ('company-membership-service','community-event-service','iam-service','b2b-networking-service','billing-payment-service')");
                    table.CheckConstraint("ck_signal_status", "status IN ('ACTIVE','INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "EngagementRiskPolicyWeight",
                columns: table => new
                {
                    engagement_risk_policy_id = table.Column<Guid>(type: "uuid", nullable: false),
                    signal_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    weight = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    cap = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EngagementRiskPolicyWeight", x => new { x.engagement_risk_policy_id, x.signal_code });
                    table.CheckConstraint("ck_weight_values", "weight BETWEEN 0 AND 100 AND cap > 0 AND cap <= 1000000");
                    table.ForeignKey(
                        name: "FK_EngagementRiskPolicyWeight_EngagementRiskPolicy_engagement_~",
                        column: x => x.engagement_risk_policy_id,
                        principalTable: "EngagementRiskPolicy",
                        principalColumn: "engagement_risk_policy_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EngagementRiskPolicyWeight_EngagementSignalDefinition_signa~",
                        column: x => x.signal_code,
                        principalTable: "EngagementSignalDefinition",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });




            migrationBuilder.CreateIndex(
                name: "IX_EngagementRiskPolicy_tenant_id",
                table: "EngagementRiskPolicy",
                column: "tenant_id",
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_EngagementRiskPolicyWeight_signal_code",
                table: "EngagementRiskPolicyWeight",
                column: "signal_code");

            migrationBuilder.CreateIndex(
                name: "IX_EngagementSignalDefinition_code",
                table: "EngagementSignalDefinition",
                column: "code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EngagementRiskPolicyWeight");

            migrationBuilder.DropTable(
                name: "EngagementRiskPolicy");

            migrationBuilder.DropTable(
                name: "EngagementSignalDefinition");

            migrationBuilder.DropColumn(
                name: "contributions",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "high_risk_notified_at",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "policy_version",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "window_days",
                table: "EngagementRiskProjection");
        }
    }
}
