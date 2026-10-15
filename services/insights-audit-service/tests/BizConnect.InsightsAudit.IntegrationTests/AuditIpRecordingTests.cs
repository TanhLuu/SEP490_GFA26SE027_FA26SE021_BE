using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Infrastructure.Exports;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests;

public sealed class AuditIpRecordingTests
{
    private sealed record Actor(Guid? AccountId, string? IpAddress) : ICurrentActor
    {
        public Guid? TenantId => null;
        public string? Role => "SUPER_ADMIN";
        public IReadOnlySet<string> Permissions => new HashSet<string>();
    }

    // Exercise the real recording path, while suppressing persistence so no local DB is touched.
    private sealed class NoDatabaseWrites : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
    }

    [Theory]
    [InlineData(true, "::ffff:203.0.113.11", "203.0.113.11")]
    [InlineData(true, null, null)]
    [InlineData(false, "203.0.113.11", null)]
    public async Task PrivilegedRecordUsesOnlyMatchingRequestsIp(bool matches, string? ip, string? expected)
    {
        var actor = Guid.NewGuid();
        await using var db = new InsightsAuditDbContext(new DbContextOptionsBuilder<InsightsAuditDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=unused;Username=unused")
            .AddInterceptors(new NoDatabaseWrites()).Options);
        var store = new ReportingStore(db, new LocalExportFiles(Path.GetTempPath()), TimeProvider.System,
            new ConfigurationBuilder().Build(), currentActor: new Actor(matches ? actor : Guid.NewGuid(), ip));
        await store.PrivilegedAsync(actor, null, "AUDIT_DOWNLOAD", Guid.NewGuid(), null, default);
        Assert.Equal(expected, Assert.Single(db.AuditEvents.Local).IpAddress);
    }
}
