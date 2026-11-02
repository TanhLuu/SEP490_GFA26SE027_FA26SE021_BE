using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;
public sealed class AcceptInvitationCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender applications, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipInvitationContext(store, actor, clock, applications, owners, delivery, queries, memberships, mediator), IRequestHandler<AcceptInvitationCommand, InvitationAcceptanceView>
{
    public async Task<InvitationAcceptanceView> Handle(AcceptInvitationCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var id = request.InvitationId;
        var ct = cancellationToken;
        var mutation = RejectExpired(await RespondAsync(companyId, id, true, ct));
        return new(View(mutation.Invitation), mutation.Application!);
    }
}
