using MediatR;

namespace BizConnect.IAM.Application.Features.Invitations.Queries.InspectInvitation;

public sealed class InspectInvitationQueryHandler(AccessInvitationService invitations) : IRequestHandler<InspectInvitationQuery, InvitationInspection>
{
    public Task<InvitationInspection> Handle(InspectInvitationQuery request, CancellationToken cancellationToken)
        => invitations.InspectAsync(request.Request.Token, cancellationToken);
}
