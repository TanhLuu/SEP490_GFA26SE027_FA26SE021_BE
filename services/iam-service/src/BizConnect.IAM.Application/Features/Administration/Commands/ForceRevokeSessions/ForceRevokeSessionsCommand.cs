using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ForceRevokeSessions;

public sealed record ForceRevokeSessionsCommand(Guid AccountId, AdminActionRequest Request) : ICommand<ForceRevokeResult>;
