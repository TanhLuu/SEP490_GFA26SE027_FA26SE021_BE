using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Audit.Queries.SearchAudit;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Audit.Queries.SearchAudit;

/// <summary>
/// The activity log is read only by an authorized caller of the same association, with a valid filter, before any owner
/// service is contacted. A Super Admin reading one association's log leaves a privileged-access record.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SearchAuditQueryHandlerTests
{
    private readonly FakeAuditStore _store = new();
    private readonly FakeAuditRefresh _refresh = new();

    private Task<PageResult<AuditEvent>> Search(TestActor actor, Guid? tenant, AuditFilter? filter = null) =>
        new SearchAuditQueryHandler(actor, _store, _refresh).Handle(new SearchAuditQuery(tenant, filter ?? TestData.AuditMonth, null), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task AdministratorReadsOwnLogAfterOwnerServicesAreReconciled()
    {
        _store.Events.Add(new AuditEvent { AuditEventId = Guid.NewGuid(), TenantId = TestData.Tenant });
        _store.Events.Add(new AuditEvent { AuditEventId = Guid.NewGuid(), TenantId = Guid.NewGuid() });

        var page = await Search(new TestActor(), TestData.Tenant);

        Assert.Equal(TestData.Tenant, Assert.Single(page.Items).TenantId);
        Assert.Equal(("SYNCHRONIZED", 1), (page.Synchronization!.Status, _refresh.Calls));
        // An administrator reading its own association's log is not privileged access.
        Assert.Empty(_store.Privileged);
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData("other-association")]
    [InlineData("platform-wide")]
    [InlineData("no-audit-permission")]
    public async Task CallerOutsideTheScopeIsRefusedBeforeAnyOwnerIsContacted(string caller)
    {
        var actor = caller == "no-audit-permission" ? new TestActor().Only("INSIGHTS_REPORT_READ", "INSIGHTS_EXPORT") : new TestActor();
        Guid? tenant = caller switch { "other-association" => Guid.NewGuid(), "platform-wide" => null, _ => TestData.Tenant };

        await Expect.Failure(() => Search(actor, tenant), 403, "FORBIDDEN");

        Assert.Equal((0, 0), (_refresh.Calls, _store.Searches));
    }
}
