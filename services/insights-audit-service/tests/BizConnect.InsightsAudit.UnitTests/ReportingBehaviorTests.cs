using System.Reflection;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class ReportingBehaviorTests
{
    private sealed record Actor(Guid? AccountId, Guid? TenantId, string? Role,
        IReadOnlySet<string> Permissions) : ICurrentActor;

    public class StoreProxy : DispatchProxy
    {
        public int Writes;
        public Action? OnSearch;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == nameof(IReportingStore.ReportAsync))
                return Task.FromResult(new ReportResult("MEMBERSHIP", (Guid)args![0]!, (PeriodFilter)args![2]!, [], [], "NOT_AVAILABLE"));
            if (method.Name == nameof(IReportingStore.SearchAsync))
            { OnSearch?.Invoke(); return Task.FromResult(new PageResult<AuditEvent>([], 1, 50, 0)); }
            if (method.Name == nameof(IReportingStore.PrivilegedAsync)) { Writes++; return Task.CompletedTask; }
            if (method.Name == nameof(IReportingStore.StatusAsync))
                return Task.FromResult<ExportStatus?>(new(Guid.NewGuid(), "ENGAGEMENT", "READY", "CSV", DateTimeOffset.UtcNow, null, null, null));
            throw new InvalidOperationException("Unexpected store call: " + method.Name);
        }
    }

    private static Actor Admin => new(Guid.NewGuid(), null, "SUPER_ADMIN",
        new HashSet<string> { "INSIGHTS_REPORT_READ", "INSIGHTS_FINANCIAL_READ", "INSIGHTS_EXPORT", "INSIGHTS_AUDIT_READ" });
    private static PeriodFilter Period => new(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow);

    [Fact]
    public async Task EmptyReportRejectsExportBeforeCreatingJob()
    {
        var service = new ReportingService(Admin, DispatchProxy.Create<IReportingStore, StoreProxy>());
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => service.Handle(
            new QueueExport(Guid.NewGuid(), new("MEMBERSHIP", "CSV", Period), null, null), default));
        Assert.Equal("REPORT_DATA_UNAVAILABLE", error.Code);
        Assert.Equal(409, error.Status);
    }

    [Fact]
    public async Task RetiredScoresCannotBeReadExportedOrDownloadedFromHistoricalJobs()
    {
        var service = new ReportingService(Admin, DispatchProxy.Create<IReportingStore, StoreProxy>());
        var tenant = Guid.NewGuid();
        Assert.Equal("REPORT_NOT_SUPPORTED", (await Assert.ThrowsAsync<InsightsFailure>(() => service.Handle(new GetReport(tenant, "ENGAGEMENT", Period), default))).Code);
        Assert.Equal("REPORT_NOT_SUPPORTED", (await Assert.ThrowsAsync<InsightsFailure>(() => service.Handle(new QueueExport(tenant, new("ENGAGEMENT", "CSV", Period), null, null), default))).Code);
        Assert.Equal(410, (await Assert.ThrowsAsync<InsightsFailure>(() => service.Handle(new GetExport(tenant, Guid.NewGuid(), false), default))).Status);
        Assert.Equal(410, (await Assert.ThrowsAsync<InsightsFailure>(() => service.Handle(new DownloadExport(tenant, Guid.NewGuid(), false), default))).Status);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task OnlyCrossTenantAdminAuditSearchWritesPrivilegedEvidence(bool tenantScope, int expectedWrites)
    {
        var store = DispatchProxy.Create<IReportingStore, StoreProxy>();
        var period = Period;
        await new ReportingService(Admin, store).Handle(new SearchAudit(
            tenantScope ? Guid.NewGuid() : null, new(period.Start, period.End), null), default);
        Assert.Equal(expectedWrites, ((StoreProxy)store).Writes);
    }

    private sealed class Refresh(string status) : IAuditRefresh
    {
        public int Calls;
        public Guid? Tenant;
        public Task<AuditSynchronization> RefreshAsync(Guid? tenant, CancellationToken ct)
        { Calls++; Tenant = tenant; return Task.FromResult(new AuditSynchronization(status, null)); }
    }

    [Theory]
    [InlineData("UPDATED")]
    [InlineData("UNAVAILABLE")]
    public async Task AdminRefreshesBeforeReadingAndReturnsDependencyStateWithoutSearchAuditNoise(string status)
    {
        var store = DispatchProxy.Create<IReportingStore, StoreProxy>();
        var refresh = new Refresh(status);
        ((StoreProxy)store).OnSearch = () => Assert.Equal(1, refresh.Calls);
        var period = Period;
        var result = await new ReportingService(Admin, store, auditRefresh: refresh).Handle(
            new SearchAudit(null, new(period.Start, period.End), null), default);
        Assert.Equal(status, result.Synchronization!.Status);
        Assert.Equal(0, ((StoreProxy)store).Writes);
    }

    [Theory]
    [InlineData("ASSOCIATION_ADMIN", false)]
    [InlineData("CUSTOM", false)]
    [InlineData("ASSOCIATION_ADMIN", true)]
    public async Task UnprivilegedGlobalAndForeignTenantReadsNeverRefreshOrReadStore(string role, bool foreignTenant)
    {
        var store = DispatchProxy.Create<IReportingStore, StoreProxy>();
        ((StoreProxy)store).OnSearch = () => Assert.Fail("Unauthorized request reached the store.");
        var actor = new Actor(Guid.NewGuid(), Guid.NewGuid(), role, new HashSet<string> { "INSIGHTS_AUDIT_READ" });
        var refresh = new Refresh("UPDATED"); var period = Period;
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => new ReportingService(actor, store, auditRefresh: refresh).Handle(
            new SearchAudit(foreignTenant ? Guid.NewGuid() : null, new(period.Start, period.End), null), default));
        Assert.Equal(403, error.Status); Assert.Equal(0, refresh.Calls);
    }

    [Fact]
    public async Task OwnTenantAuditRefreshesExactlyItsAuthorizedScope()
    {
        var store = DispatchProxy.Create<IReportingStore, StoreProxy>();
        var tenant = Guid.NewGuid(); var refresh = new Refresh("UPDATED"); var period = Period;
        var actor = new Actor(Guid.NewGuid(), tenant, "ASSOCIATION_ADMIN", new HashSet<string> { "INSIGHTS_AUDIT_READ" });
        var result = await new ReportingService(actor, store, auditRefresh: refresh).Handle(
            new SearchAudit(tenant, new(period.Start, period.End), null), default);
        Assert.Equal("UPDATED", result.Synchronization!.Status); Assert.Equal(1, refresh.Calls); Assert.Equal(tenant, refresh.Tenant);
    }

    [Theory]
    [InlineData("UNKNOWN")]
        [InlineData("PLATFORM")]
    public async Task UnsupportedReportCodeIsRejectedForBothReportsAndExports(string code)
    {
        var service = new ReportingService(Admin, DispatchProxy.Create<IReportingStore, StoreProxy>());
        Guid tenant = Guid.NewGuid();
        var read = await Assert.ThrowsAsync<InsightsFailure>(() => service.Handle(new GetReport(tenant, code, Period), default));
        var export = await Assert.ThrowsAsync<InsightsFailure>(() => service.Handle(new QueueExport(tenant, new(code, "CSV", Period), null, null), default));
        Assert.Equal("REPORT_NOT_SUPPORTED", read.Code);
        Assert.Equal("REPORT_NOT_SUPPORTED", export.Code);
        Assert.Equal(400, read.Status); Assert.Equal(400, export.Status);
    }
}
