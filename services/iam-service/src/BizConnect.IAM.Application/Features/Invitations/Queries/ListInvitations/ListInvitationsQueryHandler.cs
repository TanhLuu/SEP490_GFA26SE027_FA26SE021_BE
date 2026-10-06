using BizConnect.IAM.Application.Features.Authorization;
using MediatR;

namespace BizConnect.IAM.Application.Features.Invitations.Queries.ListInvitations;

public sealed class ListInvitationsQueryHandler(AccessInvitationService invitations) : IRequestHandler<ListInvitationsQuery, Page<InvitationView>>
{
    public Task<Page<InvitationView>> Handle(ListInvitationsQuery request, CancellationToken cancellationToken)
        => invitations.ListAsync(new(request.TargetScopeType, request.TargetScopeId), request.Status, request.InviteeEmail, request.PageNumber, request.PageSize, cancellationToken);
}
