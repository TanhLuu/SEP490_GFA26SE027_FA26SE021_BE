using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.DisableTotp;

public sealed record DisableTotpCommand(Guid AccountId, Guid SessionId, MfaPasswordRequest Request) : ICommand<Unit>;
