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
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == nameof(IReportingStore.ReportAsync))
                return Task.FromResult(new ReportResult("PLATFORM", null, (PeriodFilter)args![2]!, [], [], "NOT_AVAILABLE"));
            if (method.Name == nameof(IReportingStore.SearchAsync))
                return Task.FromResult(new PageResult<AuditEvent>([], 1, 50, 0));
            if (method.Name == nameof(IReportingStore.PrivilegedAsync)) { Writes++; return Task.CompletedTask; }
            throw new InvalidOperationException("Unexpected store call: " + method.Name);
        }
    }

    private static Actor Admin => new(Guid.NewGuid(), null, "SUPER_ADMIN",
        new HashSet<string> { "INSIGHTS_REPORT_READ", "INSIGHTS_EXPORT", "INSIGHTS_AUDIT_READ" });
    private static PeriodFilter Period => new(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow);

    [Fact]
    public async Task EmptyReportRejectsExportBeforeCreatingJob()
    {
        var service = new ReportingService(Admin, DispatchProxy.Create<IReportingStore, StoreProxy>());
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => service.Handle(
            new QueueExport(null, new("PLATFORM", "CSV", Period), null, null), default));
        Assert.Equal("REPORT_DATA_UNAVAILABLE", error.Code);
        Assert.Equal(409, error.Status);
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
}
