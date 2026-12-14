using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands.CreateInvitation;

public sealed class CreateInvitationCommandHandlerTests
{
    private readonly MembershipInvitationsWorld _w = new();
    private FakeProjections Owners() => _owners ??=new(_w.Store);
    private FakeProjections? _owners;
    private MembershipApplicationActions Applications() => new(_w.Store,_w.Actor,_w.Clock,new FakeTenantValidation(),new FakeDocuments(),new FakeMemberships(_w.Store));
    private MembershipInvitationActions Actions() => new(Applications(),_w.Store,_w.Actor,_w.Clock,Owners(),_w.Delivery,_w.Store,new FakeMemberships(_w.Store));
    private void Business() { TestData.ApprovedBusiness(_w.Store); Owners().Owners[TestData.CompanyId]=new(TestData.CompanyId,TestData.AccountId,"owner@example.com","An Nguyen"); }
    private readonly Guid _request=Guid.NewGuid();

    private Task<MembershipInvitationView> Create() =>
        new CreateInvitationCommandHandler(Actions(), _w.Store, _w.Actor, _w.Clock, Owners(), _w.Delivery).Handle(new(TestData.TenantId, new() { CompanyId = TestData.CompanyId, ClientRequestId = _request, ExpiresAt = TestData.Now.AddDays(7) }), default);

    [Fact]
    public async Task CreatesAndDeliversOneDurableInvitationAcrossReplay()
    {
        Business();

        var result = await Create();

        Assert.Equal(MembershipInvitationStatus.PENDING, result.EffectiveStatus);
        Assert.Equal(result.Invitation.InvitationId, Assert.Single(_w.Delivery.Calls));
        Assert.Single(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(1, _w.Store.Saves);

        var replay = await Create();

        Assert.Equal(result.Invitation.InvitationId, replay.Invitation.InvitationId);
        Assert.Single(_w.Store.Rows<MembershipInvitation>());
        Assert.Single(_w.Store.Rows<OutboxMessage>());
        Assert.Single(_w.Delivery.Delivered);
        Assert.Equal(1, _w.Store.Saves);
    }

    private Task<MembershipInvitationView> CreateExpiring(DateTimeOffset? expires) =>
        new CreateInvitationCommandHandler(Actions(), _w.Store, _w.Actor, _w.Clock, Owners(), _w.Delivery).Handle(new(TestData.TenantId, new() { CompanyId = TestData.CompanyId, ClientRequestId = Guid.NewGuid(), ExpiresAt = expires }), default);

    [Fact]
    public async Task SuspendedCompanyCannotBeInvited()
    {
        Business();
        _w.Store.Rows<Company>().Single(c => c.CompanyId == TestData.CompanyId).Status = CompanyStatus.SUSPENDED;

        await Expect.Failure(() => Create(), "COMPANY_NOT_ACTIVE");
        Assert.Empty(_w.Store.Rows<MembershipInvitation>());
        Assert.Empty(_w.Delivery.Calls);
    }

    [Fact]
    public async Task CompanyWithoutOwnerCannotBeInvited()
    {
        TestData.ApprovedBusiness(_w.Store);

        await Expect.Failure(() => Create(), "BUSINESS_OWNER_REQUIRED");
        Assert.Empty(_w.Store.Rows<MembershipInvitation>());
    }

    [Fact]
    public async Task WithoutADeadlineTheInvitationExpiresAtTheEndOfTheThirtiethDay()
    {
        Business();

        var result = await CreateExpiring(null);

        Assert.Equal(MembershipInvitationRules.LatestDeadline(TestData.Now), result.Invitation.ExpiresAt);
        Assert.True(result.Invitation.ExpiresAt >= TestData.Now.AddDays(30) && result.Invitation.ExpiresAt < TestData.Now.AddDays(31));
    }

    [Theory]
    [InlineData(30, null)]
    [InlineData(1, null)]
    [InlineData(31, "INVITATION_EXPIRY_TOO_LONG")]
    public async Task TheDeadlineIsAtMostThirtyDays(int days, string? error)
    {
        Business();

        if (error is null)
            Assert.Equal(TestData.Now.AddDays(days), (await CreateExpiring(TestData.Now.AddDays(days))).Invitation.ExpiresAt);
        else
        {
            await Expect.Failure(() => CreateExpiring(TestData.Now.AddDays(days)), error);
            Assert.Empty(_w.Store.Rows<MembershipInvitation>());
        }
    }

    [Fact]
    public async Task ExpiryEqualToNowIsRejected()
    {
        Business();

        await Expect.Failure(() => CreateExpiring(TestData.Now), "INVALID_INVITATION_EXPIRY");
        Assert.Empty(_w.Store.Rows<MembershipInvitation>());
    }
}
