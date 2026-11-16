using BizConnect.InsightsAudit.Infrastructure.Persistence;
using BizConnect.InsightsAudit.Infrastructure.Persistence.Seeding;
using BizConnect.Testing.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.IntegrationTests;

/// <summary>Disposable insights database after the service seed (metric catalog, classification schedule).</summary>
public sealed class InsightsDatabase : IsolatedDatabase<InsightsAuditDbContext>
{
    // Production DI checks this exact name; the cluster is still disposable and isolated.
    protected override string DatabaseName => "insights_audit_db";
    protected override Task SeedAsync(InsightsAuditDbContext context) => new InsightsAuditSeedService(context, TimeProvider.System).SeedAsync();
    public override InsightsAuditDbContext Open() => new(new DbContextOptionsBuilder<InsightsAuditDbContext>().UseNpgsql(ConnectionString).Options);
}
