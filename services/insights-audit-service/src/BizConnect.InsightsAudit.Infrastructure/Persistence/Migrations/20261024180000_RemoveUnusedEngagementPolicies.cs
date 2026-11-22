using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations;

[DbContext(typeof(InsightsAuditDbContext))]
[Migration("20261024180000_RemoveUnusedEngagementPolicies")]
public sealed class RemoveUnusedEngagementPolicies : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(RetiredEngagementPolicySchema.Up);
 protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(RetiredEngagementPolicySchema.Down);
}
