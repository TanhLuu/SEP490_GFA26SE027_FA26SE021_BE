using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authorization;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.ResendInvitation;

public sealed record ResendInvitationCommand(Guid InvitationId, VersionRequest Request) : ICommand<InvitationView>;
