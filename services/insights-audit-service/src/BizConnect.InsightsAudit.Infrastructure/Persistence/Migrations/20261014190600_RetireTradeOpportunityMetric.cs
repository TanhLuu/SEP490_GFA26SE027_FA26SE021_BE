using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations;

[DbContext(typeof(InsightsAuditDbContext))]
[Migration("20261014190600_RetireTradeOpportunityMetric")]
public sealed class RetireTradeOpportunityMetric : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DELETE FROM "MetricSnapshot" WHERE metric_definition_id IN
            (SELECT metric_definition_id FROM "MetricDefinition" WHERE code = 'TRADE_OPPORTUNITIES');
        DELETE FROM "MetricDefinition" WHERE code = 'TRADE_OPPORTUNITIES';
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Retired derived opportunity metrics cannot be reconstructed.");
}
