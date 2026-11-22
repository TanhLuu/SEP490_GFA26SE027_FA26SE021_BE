using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authentication;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaLogin;

public sealed record VerifyMfaLoginCommand(MfaChallengeRequest Request) : ICommand<TokenPair>;
