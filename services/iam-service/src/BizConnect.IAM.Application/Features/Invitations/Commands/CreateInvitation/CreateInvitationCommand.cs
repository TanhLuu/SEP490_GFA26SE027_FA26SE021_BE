using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.CreateInvitation;

public sealed record CreateInvitationCommand(CreateInvitationRequest Request) : ICommand<InvitationView>;
