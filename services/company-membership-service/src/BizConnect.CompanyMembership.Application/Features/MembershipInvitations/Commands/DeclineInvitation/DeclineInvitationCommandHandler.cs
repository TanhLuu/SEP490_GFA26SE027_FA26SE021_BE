using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation;
public sealed class DeclineInvitationCommandHandler(MembershipInvitationActions actions) : IRequestHandler<DeclineInvitationCommand, MembershipInvitationView>
{
    public async Task<MembershipInvitationView> Handle(DeclineInvitationCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var id = request.InvitationId;
        var ct = cancellationToken;
        return actions.View(actions.RejectExpired(await actions.RespondAsync(companyId, id, false, ct)).Invitation);
    }
}
