using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries.MembershipOwnerHistory;

public sealed class MembershipOwnerHistoryQueryHandlerTests
{
    private readonly MembershipsWorld _w = new();

    [Fact]
    public async Task ReturnsChronologicalRelationshipHistory()
    {
        var row = _w.ActiveMember();
        _w.Store.Seed(new MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = row.MembershipId, EventType = "RESTORED", OccurredAt = TestData.Now });
        _w.Store.Seed(new MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = row.MembershipId, EventType = "SUSPENDED", OccurredAt = TestData.Now.AddDays(-1) });

        var result = await new MembershipOwnerHistoryQueryHandler(_w.Display(), _w.Actor, _w.Store).Handle(new(TestData.CompanyId, row.MembershipId), default);

        Assert.Equal(new[] { "SUSPENDED", "RESTORED" }, result.Select(h => h.EventType));
        Assert.Equal(0, _w.Store.Saves);
    }
}
