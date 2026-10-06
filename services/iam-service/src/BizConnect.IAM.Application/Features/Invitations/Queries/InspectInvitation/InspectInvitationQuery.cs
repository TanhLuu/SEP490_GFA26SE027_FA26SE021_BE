using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Invitations.Queries.InspectInvitation;

public sealed record InspectInvitationQuery(InvitationTokenRequest Request) : IQuery<InvitationInspection>;
