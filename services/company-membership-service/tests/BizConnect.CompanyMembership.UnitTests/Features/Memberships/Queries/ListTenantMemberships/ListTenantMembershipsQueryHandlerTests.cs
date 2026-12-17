using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries.ListTenantMemberships;

public sealed class ListTenantMembershipsQueryHandlerTests
{
    private readonly MembershipsWorld _world = new();

    private Task<MembershipPage<MembershipSummary>> Handle(MembershipStatus? status = null, int page = 1, int size = 20) =>
        new ListTenantMembershipsQueryHandler(_world.Display(), _world.Actor, new FakeMemberships(_world.Store)).Handle(new(TestData.TenantId, status, page, size, null), default);

    [Fact]
    public async Task ReturnsMembershipsForTenant()
    {
        _world.ActiveMember();

        var result = await Handle();

        Assert.Single(result.Items);
    }

    [Fact]
    public async Task InvalidPageThrows()
    {
        await Expect.Failure(() => Handle(page: 0), "INVALID_PAGINATION");
    }
}
