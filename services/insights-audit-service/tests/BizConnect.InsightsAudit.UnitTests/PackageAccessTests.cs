using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class PackageAccessTests
{
    private sealed record Actor(Guid? AccountId, Guid? TenantId, string? Role, IReadOnlySet<string> Permissions) : ICurrentActor;
    private sealed class Policy : IInsightsPackagePolicy
    {
        public string? Denied { get; set; }
        public List<string> Calls { get; } = [];
        public Task RequireAsync(Guid tenant, string code, CancellationToken ct)
        {
            Calls.Add(code);
            if (code == Denied) throw new InsightsFailure(403, "PACKAGE_CAPABILITY_DISABLED");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task TenantReportsAndExports_RequireSeparateGroups_AndCannotUseForeignTenant()
    {
        var tenant = Guid.NewGuid(); var policy = new Policy();
        var actor = new Actor(Guid.NewGuid(), tenant, "ASSOCIATION_ADMIN", new HashSet<string> { "INSIGHTS_REPORT_READ", "INSIGHTS_EXPORT" });
        var read = new InsightsPackageBehavior<GetReport, ReportResult>(actor, policy);
        var called = false;
        var request = new GetReport(tenant, "MEMBERSHIP", new(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow));
        await read.Handle(request, _ => { called = true; return Task.FromResult<ReportResult>(null!); }, default);
        Assert.True(called); Assert.Empty(policy.Calls);
        request = request with { Code = "ENGAGEMENT" };
        called = false; policy.Denied = "ADVANCED_ANALYTICS";
        Assert.Equal(403, (await Assert.ThrowsAsync<InsightsFailure>(() => read.Handle(request,
            _ => { called = true; return Task.FromResult<ReportResult>(null!); }, default))).Status);
        Assert.False(called);
        policy.Calls.Clear(); policy.Denied = "REPORT_EXPORT";
        var export = new InsightsPackageBehavior<GetExport, ExportStatus>(actor, policy);
        await Assert.ThrowsAsync<InsightsFailure>(() => export.Handle(new(tenant, Guid.NewGuid(), false), _ => Task.FromResult<ExportStatus>(null!), default));
        Assert.Equal(["REPORT_EXPORT"], policy.Calls);
        policy.Calls.Clear();
        await Assert.ThrowsAsync<InsightsFailure>(() => read.Handle(request with { TenantId = Guid.NewGuid() }, _ => Task.FromResult<ReportResult>(null!), default));
        Assert.Empty(policy.Calls);
        // Audit export needs the export group, not the analytics group.
        policy.Denied = null;
        await export.Handle(new(tenant, Guid.NewGuid(), true), _ => Task.FromResult<ExportStatus>(null!), default);
        Assert.Equal(["REPORT_EXPORT"], policy.Calls);
    }
}
