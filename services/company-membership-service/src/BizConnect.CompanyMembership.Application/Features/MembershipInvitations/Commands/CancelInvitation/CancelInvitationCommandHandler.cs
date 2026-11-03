using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation;
public sealed class CancelInvitationCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender applications, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipInvitationContext(store, actor, clock, applications, owners, delivery, queries, memberships, mediator), IRequestHandler<CancelInvitationCommand, MembershipInvitationView>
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
            if (await NormalizeExpiredAsync(invitation, ct))
                return new Mutation(invitation, Expired: true);
            Pending(invitation);
            invitation.Status = MembershipInvitationStatus.CANCELLED;
            await store.SaveAsync(ct);
            return new Mutation(invitation);
        }, ct);
        return View(RejectExpired(mutation).Invitation);
    }
}
