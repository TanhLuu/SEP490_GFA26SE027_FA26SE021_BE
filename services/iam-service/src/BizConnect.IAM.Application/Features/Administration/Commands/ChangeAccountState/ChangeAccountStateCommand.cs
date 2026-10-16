using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authorization;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;

public sealed record ChangeAccountStateCommand(Guid AccountId, string Action, AdminActionRequest Request) : ICommand<AdminAccountView>;
