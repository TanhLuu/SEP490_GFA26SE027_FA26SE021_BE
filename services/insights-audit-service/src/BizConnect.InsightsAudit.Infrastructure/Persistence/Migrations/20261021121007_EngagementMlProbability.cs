using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EngagementMlProbability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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

            migrationBuilder.AddColumn<decimal>(
                name: "risk_probability",
                table: "EngagementRiskProjection",
                type: "numeric(9,8)",
                precision: 9,
                scale: 8,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_engagement_ml_probability",
                table: "EngagementRiskProjection",
                sql: "(risk_probability IS NULL AND ml_model_version IS NULL AND (ml_status IS NULL OR ml_status IN ('RULES_ONLY','MODEL_UNAVAILABLE','INSUFFICIENT_DATA'))) OR (risk_probability IS NOT NULL AND risk_probability BETWEEN 0 AND 1 AND ml_model_version IS NOT NULL AND btrim(ml_model_version) <> '' AND ml_status IS NOT NULL AND ml_status IN ('PREDICTED','DEMO_PREDICTED'))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_engagement_ml_probability",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "ml_model_version",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "ml_status",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "risk_probability",
                table: "EngagementRiskProjection");
        }
    }
}
