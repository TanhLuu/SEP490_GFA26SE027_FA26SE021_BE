using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands.CreateInvitation;

/// <summary>
/// An association may invite an active company that has a business owner. Requests are idempotent by client request ID, expire within thirty days and remain durable when delivery fails.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateInvitationCommandHandlerTests
{
    private readonly MembershipInvitationsWorld _w = new();
    private FakeCompanyOwners Owners() => _owners ??= new();
    private FakeCompanyOwners? _owners;
    private MembershipApplicationActions Applications() => new(_w.Store, _w.Actor, _w.Clock, new FakeTenantValidation(), new FakeDocuments(), new FakeMemberships(_w.Store));
    private MembershipInvitationActions Actions() => new(Applications(), _w.Store, _w.Actor, _w.Clock, Owners(), _w.Delivery, _w.Store, new FakeMemberships(_w.Store));
    private void Business() { TestData.ApprovedBusiness(_w.Store); Owners().Owners[TestData.CompanyId] = new(TestData.CompanyId, TestData.AccountId, "owner@example.com", "An Nguyen"); }
    private readonly Guid _request = Guid.NewGuid();

    private Task<MembershipInvitationView> Create() =>
        new CreateInvitationCommandHandler(Actions(), _w.Store, _w.Actor, _w.Clock, Owners(), _w.Delivery).Handle(new(TestData.TenantId, new()
        {
            CompanyId = TestData.CompanyId,
            ClientRequestId = _request,
            ExpiresAt = TestData.Now.AddDays(7)
        }), default);

    [Trait("Type", "N")]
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
        new CreateInvitationCommandHandler(Actions(), _w.Store, _w.Actor, _w.Clock, Owners(), _w.Delivery).Handle(new(TestData.TenantId, new()
        {
            CompanyId = TestData.CompanyId,
            ClientRequestId = Guid.NewGuid(),
            ExpiresAt = expires
        }), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task SuspendedCompanyCannotBeInvited()
    {
        Business();
        _w.Store.Rows<Company>().Single(c => c.CompanyId == TestData.CompanyId).Status = CompanyStatus.SUSPENDED;

        await Expect.Failure(() => Create(), "COMPANY_NOT_ACTIVE");
        Assert.Empty(_w.Store.Rows<MembershipInvitation>());
        Assert.Empty(_w.Delivery.Calls);
    }

    [Trait("Type", "B")]
    [Fact]
    public Task InvitationAcceptsThirtyDays() => TheDeadlineIsAtMostThirtyDays(30, null);

    [Trait("Type", "N")]
    [Fact]
    public Task InvitationAcceptsOneDay() => TheDeadlineIsAtMostThirtyDays(1, null);

    [Trait("Type", "A")]
    [Fact]
    public Task InvitationBeyondThirtyDaysIsRejected() => TheDeadlineIsAtMostThirtyDays(31, "INVITATION_EXPIRY_TOO_LONG");

    private async Task TheDeadlineIsAtMostThirtyDays(int days, string? error)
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

    [Trait("Type", "B")]
    [Fact]
    public async Task ExpiryEqualToNowIsRejected()
    {
        Business();

        await Expect.Failure(() => CreateExpiring(TestData.Now), "INVALID_INVITATION_EXPIRY");
        Assert.Empty(_w.Store.Rows<MembershipInvitation>());
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task FailedDeliveryStillLeavesDurableInvitation()
    {
        Business();
        _w.Delivery.Failure = new InvalidOperationException("notification service unavailable");

        var result = await Create();

        Assert.Equal(MembershipInvitationStatus.PENDING, result.EffectiveStatus);
        Assert.Single(_w.Delivery.Calls);
        Assert.Empty(_w.Delivery.Delivered);
        Assert.Single(_w.Store.Rows<MembershipInvitation>());
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }
}
