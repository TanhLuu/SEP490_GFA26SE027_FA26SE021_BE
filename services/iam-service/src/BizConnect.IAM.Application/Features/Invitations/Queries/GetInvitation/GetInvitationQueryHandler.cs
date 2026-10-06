using MediatR;

namespace BizConnect.IAM.Application.Features.Invitations.Queries.GetInvitation;

public sealed class GetInvitationQueryHandler(AccessInvitationService invitations) : IRequestHandler<GetInvitationQuery, InvitationView>
{
    public Task<InvitationView> Handle(GetInvitationQuery request, CancellationToken cancellationToken)
        => invitations.GetAsync(request.InvitationId, cancellationToken);
}
