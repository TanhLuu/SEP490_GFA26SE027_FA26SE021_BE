using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMySession;

public sealed record RevokeMySessionCommand(Guid AccountId, Guid TargetSessionId) : ICommand<Unit>;
