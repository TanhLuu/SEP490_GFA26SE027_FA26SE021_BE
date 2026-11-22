using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmTotp;

public sealed record ConfirmTotpCommand(Guid AccountId, Guid SessionId, MfaConfirmRequest Request, bool Reset) : ICommand<MfaRecoveryResult>;
