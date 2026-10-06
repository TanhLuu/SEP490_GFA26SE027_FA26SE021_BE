using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ChangePassword;

public sealed record ChangePasswordCommand(Guid AccountId, ChangePasswordRequest Request) : ICommand<Unit>;
