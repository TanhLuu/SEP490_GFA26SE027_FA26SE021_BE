using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Invitations.Queries.GetInvitation;

public sealed record GetInvitationQuery(Guid InvitationId) : IQuery<InvitationView>;
