using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authorization;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.CancelInvitation;

public sealed record CancelInvitationCommand(Guid InvitationId, VersionRequest Request) : ICommand<InvitationView>;
