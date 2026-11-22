using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ResendVerification;

public sealed record ResendVerificationCommand(EmailRequest Request) : ICommand<Unit>;
