using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authentication;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaRecovery;

public sealed record VerifyMfaRecoveryCommand(MfaRecoveryRequest Request) : ICommand<TokenPair>;
