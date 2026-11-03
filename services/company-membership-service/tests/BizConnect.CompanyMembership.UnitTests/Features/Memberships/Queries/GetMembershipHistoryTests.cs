using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries;

// FN-030-01 View member list, profile and history (AA)
public sealed class GetMembershipHistoryTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private FakeMemberships Members() => new(_store);
    private Membership ActiveMember() { TestData.ApprovedBusiness(_store); return TestData.Member(_store); }
    private MembershipDisplayReaderActions Display() => new(_store,_clock);
    private MembershipLifecycleActions Lifecycle() => new(_store,_actor,_clock,_store,Members(),Display());

    [Fact, UnitCase("FN-030-01", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_01_UTCID05_ReturnsChronologicalRelationshipHistory()
    {
        var row = ActiveMember();
        _store.Seed(new MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = row.MembershipId, EventType = "RESTORED", OccurredAt = TestData.Now });
        _store.Seed(new MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = row.MembershipId, EventType = "SUSPENDED", OccurredAt = TestData.Now.AddDays(-1) });

        var result = await new GetMembershipHistoryQueryHandler(Lifecycle(), _store, _actor).Handle(new(TestData.TenantId, row.MembershipId), default);

        Assert.Equal(new[] { "SUSPENDED", "RESTORED" }, result.Select(h => h.EventType));
        Assert.Equal(0, _store.Saves);
    }
}
