using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ForgotPassword;

public sealed record ForgotPasswordCommand(EmailRequest Request) : ICommand<Unit>;
