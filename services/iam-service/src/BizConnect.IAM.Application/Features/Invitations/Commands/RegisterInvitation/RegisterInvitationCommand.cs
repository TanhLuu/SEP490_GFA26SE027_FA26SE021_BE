using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.RegisterInvitation;

public sealed record RegisterInvitationCommand(RegisterInvitationRequest Request) : ICommand<InvitationAcceptance>;
