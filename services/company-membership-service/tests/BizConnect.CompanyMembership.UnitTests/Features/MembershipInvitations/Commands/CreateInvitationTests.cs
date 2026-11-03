using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands;

// FN-026-01 Send, view and cancel join invitations (AA)
public sealed class CreateInvitationTests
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

    [Fact, UnitCase("FN-026-01", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request; then replay the same request",
        Return = "Expected result and side effects; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN026_01_UTCID03_CreatesAndDeliversOneDurableInvitationAcrossReplay()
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
}
