using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation;
public sealed class DeclineInvitationCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender applications, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipInvitationContext(store, actor, clock, applications, owners, delivery, queries, memberships, mediator), IRequestHandler<DeclineInvitationCommand, MembershipInvitationView>
{
    public async Task<MembershipInvitationView> Handle(DeclineInvitationCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var id = request.InvitationId;
        var ct = cancellationToken;
        return View(RejectExpired(await RespondAsync(companyId, id, false, ct)).Invitation);
    }
}
