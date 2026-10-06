using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;

public sealed record RegisterAccountCommand(RegisterRequest Request) : ICommand<RegisteredAccount>;
