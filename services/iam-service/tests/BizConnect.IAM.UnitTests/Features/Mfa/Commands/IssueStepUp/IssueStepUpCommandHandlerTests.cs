using System.Security.Cryptography;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Mfa.Commands.IssueStepUp;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Infrastructure.Security;
using BizConnect.IAM.UnitTests.Common;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.IssueStepUp;

/// <summary>
/// A sensitive action requires password proof plus an authenticator code when MFA is enabled.
/// </summary>
[Trait("Scope", "Core")]
public sealed class IssueStepUpCommandHandlerTests
{
    private sealed class Tokens : IStepUpTokenService
    {
        public List<(Guid Account, string Purpose, bool Mfa)> Issued { get; } = [];
        public StepUpResult Issue(Guid accountId, Guid sessionId, string purpose, bool mfa, DateTimeOffset now)
        {
            Issued.Add((accountId, purpose, mfa));
            return new StepUpResult { Token = "step-up", ExpiresAt = now.AddMinutes(5) };
        }
    }

    private sealed class Keys : IRsaSigningKeys
    {
        private static readonly RSA Rsa = RSA.Create(2048);
        public RsaSecurityKey PrivateKey { get; } = new(Rsa) { KeyId = "k1" };
        public RsaSecurityKey PublicKey { get; } = new(RSA.Create(Rsa.ExportParameters(false))) { KeyId = "k1" };
    }

    private readonly Tokens _tokens = new();

    private Task<StepUpResult> StepUp(MfaFlow f, string password = "Password1!", string? code = null, string purpose = StepUpPurposes.PayoutAccount) =>
        new IssueStepUpCommandHandler(f.H.MfaActions(), f.H.Mfa, _tokens)
            .Handle(new(f.Id, f.Session.SessionId, new StepUpRequest { Purpose = purpose, CurrentPassword = password, Code = code }), default);

    [Fact]
    public async Task PasswordGivesProof()
    {
        var f = new MfaFlow();

        await StepUp(f);

        Assert.Equal((f.Id, StepUpPurposes.PayoutAccount, false), Assert.Single(_tokens.Issued));
    }

    [Fact]
    public async Task MfaAccountsAlsoGiveCode()
    {
        var f = new MfaFlow();
        f.ActiveFactor();

        await StepUp(f, code: "123456");

        Assert.True(Assert.Single(_tokens.Issued).Mfa);
        Assert.Equal(FixedClock.T0, f.Session.MfaVerifiedAt);
    }
}
