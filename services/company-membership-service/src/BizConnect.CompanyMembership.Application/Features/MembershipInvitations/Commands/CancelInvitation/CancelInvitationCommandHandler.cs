using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation;
public sealed class CancelInvitationCommandHandler(MembershipInvitationActions actions, ICompanyDataStore store, IBusinessActor actor, IMembershipStore memberships) : IRequestHandler<CancelInvitationCommand, MembershipInvitationView>
{
    public async Task<MembershipInvitationView> Handle(CancelInvitationCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.InvitationId;
        var ct = cancellationToken;
        var mutation = await store.TransactionAsync(async () =>
        {
            await actor.AssociationAsync(tenantId, ct);
            var invitation = await memberships.LockInvitationAsync(id, tenantId, null, ct) ?? throw new BusinessException(404, "INVITATION_NOT_FOUND");
            if (await actions.NormalizeExpiredAsync(invitation, ct))
                return new MembershipInvitationActions.Mutation(invitation, Expired: true);
            MembershipInvitationActions.Pending(invitation);
            invitation.Status = MembershipInvitationStatus.CANCELLED;
            await store.SaveAsync(ct);
            return new MembershipInvitationActions.Mutation(invitation);
        }, ct);
        return actions.View(actions.RejectExpired(mutation).Invitation);
    }
}
