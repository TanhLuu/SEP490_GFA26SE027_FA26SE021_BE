using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands.CancelInvitation;

/// <summary>
/// Only the inviting association may cancel a pending invitation under a scoped lock. Other associations cannot see or change it.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CancelInvitationCommandHandlerTests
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
    public async Task CancelsPendingInvitationUnderScopedLock()
    {
        var row = Seed();
        var memberships = new FakeMemberships(_w.Store);

        var result = await new CancelInvitationCommandHandler(Actions(), _w.Store, _w.Actor, memberships).Handle(new(TestData.TenantId, row.InvitationId), default);

        Assert.Equal(MembershipInvitationStatus.CANCELLED, result.EffectiveStatus);
        Assert.Equal(("invitation", row.InvitationId, TestData.TenantId), Assert.Single(memberships.Locks));
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OtherAssociationCannotCancel()
    {
        var row = Seed();
        row.TenantId = Guid.NewGuid();

        await Expect.Failure(() => new CancelInvitationCommandHandler(Actions(), _w.Store, _w.Actor, new FakeMemberships(_w.Store)).Handle(new(TestData.TenantId, row.InvitationId), default), "INVITATION_NOT_FOUND", status: 404);
        Assert.Equal(MembershipInvitationStatus.PENDING, _w.Store.Rows<MembershipInvitation>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ExpiredInvitationCannotBeCancelled()
    {
        var row = Seed();
        row.ExpiresAt = TestData.Now.AddSeconds(-1);

        await Expect.Failure(() =>
            new CancelInvitationCommandHandler(Actions(), _w.Store, _w.Actor, new FakeMemberships(_w.Store)).Handle(new(TestData.TenantId, row.InvitationId), default),
            "INVITATION_EXPIRED", 409);
        Assert.Equal(MembershipInvitationStatus.EXPIRED, _w.Store.Rows<MembershipInvitation>().Single().Status);
    }
}
