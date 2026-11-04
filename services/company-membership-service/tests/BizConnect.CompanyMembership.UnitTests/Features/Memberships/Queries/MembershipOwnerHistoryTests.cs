using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries;

// FN-030-03 View membership status, leave or rejoin (Business)
public sealed class MembershipOwnerHistoryTests
{
    private readonly MembershipsWorld _w = new();

    [Fact, UnitCase("FN-030-03", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_03_UTCID05_ReturnsChronologicalRelationshipHistory()
    {
        var row = _w.ActiveMember();
        _w.Store.Seed(new MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = row.MembershipId, EventType = "RESTORED", OccurredAt = TestData.Now });
        _w.Store.Seed(new MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = row.MembershipId, EventType = "SUSPENDED", OccurredAt = TestData.Now.AddDays(-1) });

        var result = await new MembershipOwnerHistoryQueryHandler(_w.Display(), _w.Actor, _w.Store).Handle(new(TestData.CompanyId, row.MembershipId), default);

        Assert.Equal(new[] { "SUSPENDED", "RESTORED" }, result.Select(h => h.EventType));
        Assert.Equal(0, _w.Store.Saves);
    }
}
