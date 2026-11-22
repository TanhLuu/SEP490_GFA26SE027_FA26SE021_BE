using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.VerifyEmail;

public sealed record VerifyEmailCommand(VerifyEmailRequest Request) : ICommand<Unit>;
