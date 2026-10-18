using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations;

[DbContext(typeof(InsightsAuditDbContext))]
[Migration("20261018090000_RetireConnectionOutcomeMetric")]
public sealed class RetireConnectionOutcomeMetric : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DELETE FROM "MetricSnapshot" WHERE metric_definition_id IN
            (SELECT metric_definition_id FROM "MetricDefinition" WHERE code = 'OUTCOMES');
        DELETE FROM "MetricDefinition" WHERE code = 'OUTCOMES';
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Retired derived connection outcome metrics cannot be reconstructed.");
}
