using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;
public partial class DeploymentOwnedAiRuntime : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Only technical capacity is retired. Paid prices, periods and monthly question/analysis limits are untouched.
        migrationBuilder.Sql("""
            DELETE FROM plan_version_quotas WHERE quota_id IN
                (SELECT quota_id FROM quota_definitions WHERE code = 'AI_CONCURRENT_REQUESTS');
            DELETE FROM quota_definitions WHERE code = 'AI_CONCURRENT_REQUESTS';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Historical per-plan hardware shares cannot be reconstructed from the global runtime configuration.
    }
}
