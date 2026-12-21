using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands.DeclineInvitation;

/// <summary>
/// Declining a pending invitation records the owner response without creating a membership application.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DeclineInvitationCommandHandlerTests
{
    private readonly MembershipInvitationsWorld _w = new();
    private FakeCompanyOwners Owners() => _owners ??= new();
    private FakeCompanyOwners? _owners;
    private MembershipApplicationActions Applications() => new(_w.Store, _w.Actor, _w.Clock, new FakeTenantValidation(), new FakeDocuments(), new FakeMemberships(_w.Store));
    private MembershipInvitationActions Actions() => new(Applications(), _w.Store, _w.Actor, _w.Clock, Owners(), _w.Delivery, _w.Store, new FakeMemberships(_w.Store));
    private void Business() { TestData.ApprovedBusiness(_w.Store); Owners().Owners[TestData.CompanyId] = new(TestData.CompanyId, TestData.AccountId, "owner@example.com", "An Nguyen"); }
    private MembershipInvitation Seed(MembershipInvitationStatus status = MembershipInvitationStatus.PENDING)
    {
        Business(); return _w.Store.Seed(new MembershipInvitation
        {
            InvitationId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            CompanyId = TestData.CompanyId,
            InvitedByAccountId = TestData.AccountId,
            Status = status,
            ExpiresAt = TestData.Now.AddDays(7),
            CreatedAt = TestData.Now.AddDays(-1)
        });
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RecordsOwnerDeclineWithoutApplication()
    {
        var row = Seed();

        var result = await new DeclineInvitationCommandHandler(Actions()).Handle(new(TestData.CompanyId, row.InvitationId), default);

        Assert.Equal(MembershipInvitationStatus.DECLINED, result.EffectiveStatus);
        Assert.Equal(TestData.AccountId, result.Invitation.RespondedByAccountId);
        Assert.Empty(_w.Store.Rows<MembershipApplication>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ExpiredInvitationIsMarkedExpiredInsteadOfDeclined()
    {
        var row = Seed();
        row.ExpiresAt = TestData.Now.AddSeconds(-1);

        await Expect.Failure(() => new DeclineInvitationCommandHandler(Actions()).Handle(new(TestData.CompanyId, row.InvitationId), default), "INVITATION_EXPIRED", 409);
        Assert.Equal(MembershipInvitationStatus.EXPIRED, _w.Store.Rows<MembershipInvitation>().Single().Status);
        Assert.Empty(_w.Store.Rows<MembershipApplication>());
    }
}
