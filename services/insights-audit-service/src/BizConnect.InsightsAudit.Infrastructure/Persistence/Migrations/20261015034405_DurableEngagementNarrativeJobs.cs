using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DurableEngagementNarrativeJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EngagementNarrativeJob",
                columns: table => new
                {
                    job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lease_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lease_token = table.Column<Guid>(type: "uuid", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    prepared_summary_json = table.Column<string>(type: "character varying(16384)", maxLength: 16384, nullable: true),
                    subject_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    expected_level = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: true),
                    engagement_level = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    rationale_text = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    duplicate = table.Column<bool>(type: "boolean", nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EngagementNarrativeJob", x => x.job_id);
                    table.CheckConstraint("ck_engagement_narrative_job_attempts", "attempts >= 0");
                    table.CheckConstraint("ck_engagement_narrative_job_preparation", "(prepared_summary_json IS NULL AND subject_version IS NULL AND expected_level IS NULL) OR (prepared_summary_json IS NOT NULL AND subject_version IS NOT NULL AND expected_level IS NOT NULL AND expected_level IN ('LOW','MEDIUM','HIGH'))");
                    table.CheckConstraint("ck_engagement_narrative_job_result", "status <> 'SUCCEEDED' OR (analysis_id IS NOT NULL AND engagement_level IS NOT NULL AND engagement_level IN ('LOW','MEDIUM','HIGH','UNKNOWN') AND rationale_text IS NOT NULL AND duplicate IS NOT NULL)");
                    table.CheckConstraint("ck_engagement_narrative_job_status", "status IN ('QUEUED','RUNNING','SUCCEEDED','FAILED')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EngagementNarrativeJob_completed_at",
                table: "EngagementNarrativeJob",
                column: "completed_at");

            migrationBuilder.CreateIndex(
                name: "IX_EngagementNarrativeJob_status_lease_until_requested_at",
                table: "EngagementNarrativeJob",
                columns: new[] { "status", "lease_until", "requested_at" });

            migrationBuilder.CreateIndex(
                name: "IX_EngagementNarrativeJob_tenant_id_requested_by_account_id_cl~",
                table: "EngagementNarrativeJob",
                columns: new[] { "tenant_id", "requested_by_account_id", "client_request_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EngagementNarrativeJob");
        }
    }
}
