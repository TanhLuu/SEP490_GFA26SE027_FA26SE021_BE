using Microsoft.EntityFrameworkCore;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using BizConnect.Report5;
namespace BizConnect.InsightsAudit.IntegrationTests;

public sealed class Report5Fixture : Report5Postgres<InsightsAuditDbContext>
{
    protected override string DatabaseName => "insights_audit_db";
    public override InsightsAuditDbContext Open() => new(new DbContextOptionsBuilder<InsightsAuditDbContext>().UseNpgsql(ConnectionString).Options);
    public Report5Api Api() => new(ConnectionString, Report5Api.DirectoryFor("insights-audit-service", "BizConnect.InsightsAudit.API"));
}
