using BizConnect.InsightsAudit.Application.Features.Audit.Queries.SearchAudit;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Audit.Queries;

// FN-060-01 Search activity log
public sealed class SearchAuditTests
{
    private readonly FakeAuditStore _store = new();
    private readonly FakeAuditRefresh _refresh = new();

    private Task<Application.Common.PageResult<AuditEvent>> Search(TestActor actor) =>
        new SearchAuditQueryHandler(actor, _store, _refresh).Handle(new SearchAuditQuery(TestData.Tenant, TestData.AuditMonth, null), default);

    [Fact, UnitCase("FN-060-01", "UTCID01", "N", Pre = "Association has 1 audit event; owner services reachable", Input = "30-day search",
        Return = "The event, with synchronization status")]
    public async Task FN060_01_UTCID01_ReturnsAssociationEvents()
    {
        _store.Events.Add(new AuditEvent { AuditEventId = Guid.NewGuid(), TenantId = TestData.Tenant });

        var page = await Search(new TestActor());

        Assert.Single(page.Items);
        Assert.Equal("SYNCHRONIZED", page.Synchronization!.Status);
    }

    [Fact, UnitCase("FN-060-01", "UTCID02", "A", Pre = "Admin without audit permission", Input = "30-day search",
        Return = "Refused before contacting owner services", Exception = "InsightsFailure 403 FORBIDDEN")]
    public async Task FN060_01_UTCID02_NoAuditPermissionIsRefusedEarly()
    {
        var actor = new TestActor { Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" } };

        await Expect.Failure(() => Search(actor), 403, "FORBIDDEN");
        Assert.Equal(0, _refresh.Calls);
    }

    [Fact, UnitCase("FN-060-01", "UTCID03", "N", Pre = "Super Admin with audit permission", Input = "search one association's log",
        Return = "Results returned and the privileged access itself recorded")]
    public async Task FN060_01_UTCID03_SuperAdminAccessIsRecorded()
    {
        var actor = TestActor.SuperAdmin();
        actor.Permissions = new HashSet<string> { "INSIGHTS_AUDIT_READ" };

        await Search(actor);

        Assert.Equal(["AUDIT_SEARCH"], _store.Privileged);
    }

    [Fact, UnitCase("FN-060-01", "UTCID05", "B", Pre = "Admin with audit permission", Input = "search text of 201 characters (max 200)", Return = "Rejected before contacting owner services",
        Exception = "InsightsFailure 400 INVALID_FILTER")]
    public async Task FN060_01_UTCID05_SearchOver200IsRejected()
    {
        var search = new SearchAuditQueryHandler(new TestActor(), _store, _refresh)
            .Handle(new SearchAuditQuery(TestData.Tenant, TestData.AuditMonth with { Search = new string('s', 201) }, null), default);

        await Expect.Failure(() => search, 400, "INVALID_FILTER");
        Assert.Equal(0, _refresh.Calls);
    }
}
