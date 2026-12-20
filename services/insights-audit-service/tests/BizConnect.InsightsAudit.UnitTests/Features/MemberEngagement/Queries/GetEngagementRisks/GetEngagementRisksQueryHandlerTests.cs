using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries.GetEngagementRisks;

/// <summary>
/// Member engagement is association work: its staff with report read see the current members with the chosen filter;
/// a Super Admin and other associations do not. Invalid paging or sorting never reaches the store.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetEngagementRisksQueryHandlerTests
{
    private readonly FakeRiskStore _store = new();
    private readonly EngagementMember[] _roster =
        [new(TestData.Tenant, Guid.NewGuid(), Guid.NewGuid()), new(TestData.Tenant, Guid.NewGuid(), Guid.NewGuid())];

    private Task<EngagementDashboardPage> Get(TestActor actor, int page = 1, int size = 20, EngagementQuery? filter = null) =>
        new GetEngagementRisksQueryHandler(actor, _store, new FakeRoster(_roster)).Handle(new GetEngagementRisksQuery(TestData.Tenant, page, size, filter), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task CurrentMembersAreReadWithTheChosenFilter()
    {
        var filter = new EngagementQuery(EngagementClassification.NEEDS_ATTENTION, EngagementSort.Priority);

        await Get(new TestActor(), 2, 20, filter);

        var read = _store.Last!.Value;
        Assert.Equal((TestData.Tenant, 2, 20, filter), (read.Tenant, read.Page, read.Size, read.Query));
        Assert.Equal(_roster, read.Roster);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task DelegatedStaffWithReportReadMayRead()
    {
        await Get(TestActor.Staff());

        Assert.NotNull(_store.Last);
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData("super-admin")]
    [InlineData("other-association")]
    [InlineData("no-report-read")]
    public async Task CallerOutsideMemberSupportIsRefused(string caller)
    {
        await Expect.Failure(() => Get(TestActor.Outsider(caller)), 403, "FORBIDDEN");

        Assert.Null(_store.Last);
    }
}
