using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.AcceptInvitation;

public sealed record AcceptInvitationCommand(InvitationTokenRequest Request) : ICommand<InvitationAcceptance>;
