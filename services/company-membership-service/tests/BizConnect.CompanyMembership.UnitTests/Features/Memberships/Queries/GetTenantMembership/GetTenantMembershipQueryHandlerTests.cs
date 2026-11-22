using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries.GetTenantMembership;

public sealed class GetTenantMembershipQueryHandlerTests
{
    private readonly MembershipsWorld _world = new();

    private Task<MembershipSummary> Handle(Guid membershipId) =>
        new GetTenantMembershipQueryHandler(_world.Display(), _world.Store, _world.Actor).Handle(new(TestData.TenantId, membershipId), default);

    [Fact]
    public async Task ReturnsTenantMembershipSummary()
    {
        TestData.ApprovedBusiness(_world.Store);
        var m = _world.Store.Seed(new Membership
        {
            MembershipId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            CompanyId = TestData.CompanyId,
            Status = MembershipStatus.ACTIVE,
            CreatedAt = TestData.Now,
            UpdatedAt = TestData.Now,
            Version = 1
        });

        var result = await Handle(m.MembershipId);

        Assert.Equal(m.MembershipId, result.MembershipId);
    }

    [Fact]
    public async Task NotFoundThrows()
    {
        await Expect.Failure(() => Handle(Guid.NewGuid()), "MEMBERSHIP_NOT_FOUND");
    }
}
