using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries.GetMembershipHistory;

public sealed class GetMembershipHistoryQueryHandlerTests
{
    private readonly MembershipsWorld _world = new();
    private MembershipLifecycleActions Actions() => new(_world.Store, _world.Actor, _world.Clock, _world.Store, new FakeMemberships(_world.Store), _world.Display());

    private Task<IReadOnlyList<MembershipHistoryView>> Handle(Guid membershipId) =>
        new GetMembershipHistoryQueryHandler(Actions(), _world.Store, _world.Actor).Handle(new(TestData.TenantId, membershipId), default);

    [Fact]
    public async Task ReturnsMembershipHistory()
    {
        var member = _world.ActiveMember();
        _world.Store.Seed(new MembershipHistory
        {
            HistoryId = Guid.NewGuid(),
            MembershipId = member.MembershipId,
            EventType = "ACTIVATED",
            OccurredAt = TestData.Now
        });

        var result = await Handle(member.MembershipId);

        Assert.Single(result);
    }

    [Fact]
    public async Task MissingMembershipThrowsNotFound()
    {
        await Expect.Failure(() => Handle(Guid.NewGuid()), "MEMBERSHIP_NOT_FOUND");
    }
}
