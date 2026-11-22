using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ResetPassword;

public sealed record ResetPasswordCommand(ResetPasswordRequest Request) : ICommand<Unit>;
