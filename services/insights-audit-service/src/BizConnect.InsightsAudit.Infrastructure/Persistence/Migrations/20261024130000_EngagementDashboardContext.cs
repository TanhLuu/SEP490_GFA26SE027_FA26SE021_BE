using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations;

[DbContext(typeof(InsightsAuditDbContext))]
[Migration("20261024130000_EngagementDashboardContext")]
public sealed class EngagementDashboardContext : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "context_json", table: "EngagementRiskProjection", type: "jsonb", nullable: true);
        migrationBuilder.AddCheckConstraint(name: "ck_engagement_context", table: "EngagementRiskProjection",
            sql: "context_json IS NULL OR (jsonb_typeof(context_json) = 'object' AND octet_length(context_json::text) <= 16384)");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(name: "ck_engagement_context", table: "EngagementRiskProjection");
        migrationBuilder.DropColumn(name: "context_json", table: "EngagementRiskProjection");
    }
}
