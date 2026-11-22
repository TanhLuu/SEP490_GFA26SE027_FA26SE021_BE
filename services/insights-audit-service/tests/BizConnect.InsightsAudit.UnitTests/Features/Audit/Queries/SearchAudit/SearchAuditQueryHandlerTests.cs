using BizConnect.InsightsAudit.Application.Features.Audit.Queries.SearchAudit;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Audit.Queries.SearchAudit;

public sealed class SearchAuditQueryHandlerTests
{
    private readonly FakeAuditStore _store = new();
    private readonly FakeAuditRefresh _refresh = new();

    private Task<Application.Common.PageResult<AuditEvent>> Search(TestActor actor) =>
        new SearchAuditQueryHandler(actor, _store, _refresh).Handle(new SearchAuditQuery(TestData.Tenant, TestData.AuditMonth, null), default);

    [Fact]
    public async Task ReturnsAssociationEvents()
    {
        _store.Events.Add(new AuditEvent { AuditEventId = Guid.NewGuid(), TenantId = TestData.Tenant });

        var page = await Search(new TestActor());

        Assert.Single(page.Items);
        Assert.Equal("SYNCHRONIZED", page.Synchronization!.Status);
    }

    [Fact]
    public async Task NoAuditPermissionIsRefusedEarly()
    {
        var actor = new TestActor { Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" } };

        await Expect.Failure(() => Search(actor), 403, "FORBIDDEN");
        Assert.Equal(0, _refresh.Calls);
    }
}
