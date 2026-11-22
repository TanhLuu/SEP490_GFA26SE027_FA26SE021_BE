using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.SetupTotp;

public sealed record SetupTotpCommand(Guid AccountId, Guid SessionId, MfaPasswordRequest Request, bool Reset) : ICommand<MfaSetupResult>;
