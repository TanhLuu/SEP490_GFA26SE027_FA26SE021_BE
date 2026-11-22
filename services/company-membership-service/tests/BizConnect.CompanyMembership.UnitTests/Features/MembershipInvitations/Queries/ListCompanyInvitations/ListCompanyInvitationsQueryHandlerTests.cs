using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Queries.ListCompanyInvitations;

public sealed class ListCompanyInvitationsQueryHandlerTests
{
    private readonly MembershipInvitationsWorld _world = new();
    private FakeMemberships Members() => new(_world.Store);
    private MembershipDisplayReaderActions Display() => new(_world.Store, _world.Clock);
    private MembershipInvitationActions Actions()
    {
        var apps = new MembershipApplicationActions(_world.Store, _world.Actor, _world.Clock, new FakeTenantValidation(), new FakeDocuments(), Members());
        return new MembershipInvitationActions(apps, _world.Store, _world.Actor, _world.Clock, new FakeProjections(_world.Store), _world.Delivery, _world.Store, Members());
    }

    private Task<MembershipPage<MembershipInvitationView>> Handle(MembershipInvitationStatus? status = null, int page = 1, int size = 20) =>
        new ListCompanyInvitationsQueryHandler(Display(), Actions(), _world.Actor, _world.Clock, Members())
            .Handle(new(TestData.CompanyId, status, page, size), default);

    [Fact]
    public async Task ReturnsCompanyInvitations()
    {
        TestData.ApprovedBusiness(_world.Store);
        _world.Store.Seed(new MembershipInvitation
        {
            InvitationId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            CompanyId = TestData.CompanyId,
            InvitedByAccountId = TestData.AccountId,
            Status = MembershipInvitationStatus.PENDING,
            CreatedAt = TestData.Now,
            ExpiresAt = TestData.Now.AddDays(7)
        });

        var result = await Handle();

        Assert.Single(result.Items);
    }

    [Fact]
    public async Task InvalidStatusThrows()
    {
        await Expect.Failure(() => Handle(status: (MembershipInvitationStatus)999), "INVALID_STATUS");
    }

    [Fact]
    public async Task InvalidPageThrows()
    {
        await Expect.Failure(() => Handle(page: 0), "INVALID_PAGINATION");
    }
}
