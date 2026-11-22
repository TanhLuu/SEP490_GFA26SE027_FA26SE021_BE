using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.ReverifyMfa;

public sealed record ReverifyMfaCommand(Guid AccountId, Guid SessionId, MfaCodeRequest Request) : ICommand<Unit>;
