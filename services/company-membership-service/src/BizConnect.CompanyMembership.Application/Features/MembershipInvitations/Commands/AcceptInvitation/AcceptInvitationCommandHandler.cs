using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;
public sealed class AcceptInvitationCommandHandler(MembershipInvitationActions actions) : IRequestHandler<AcceptInvitationCommand, InvitationAcceptanceView>
{
    public async Task<InvitationAcceptanceView> Handle(AcceptInvitationCommand request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var id = request.InvitationId;
        var ct = cancellationToken;
        var mutation = actions.RejectExpired(await actions.RespondAsync(companyId, id, true, ct));
        return new(actions.View(mutation.Invitation), mutation.Application!);
    }
}
