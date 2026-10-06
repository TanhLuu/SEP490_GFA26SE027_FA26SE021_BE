using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.RegenerateRecoveryCodes;

public sealed record RegenerateRecoveryCodesCommand(Guid AccountId, Guid SessionId, MfaPasswordRequest Request) : ICommand<MfaRecoveryResult>;
