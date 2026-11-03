using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Administration.Commands.HandOverAccount;

public sealed record HandOverAccountCommand(Guid AccountId, AccountHandoverRequest Request) : ICommand<AccountHandoverResult>;
