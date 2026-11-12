using System.Security.Cryptography;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.IssueStepUp;
using BizConnect.IAM.Infrastructure.Security;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands;

// FN-051-01 View and submit the association receiving account: the submitter re-enters the password (and MFA code) first.
public sealed class StepUpTests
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

    [Fact, UnitCase("FN-051-01", "UTCID03", "N", Pre = "Signed in, MFA on", Input = "password + TOTP 123456",
        Return = "Proof with MFA; the session's recent-MFA time refreshed")]
    public async Task FN051_01_UTCID03_MfaAccountsAlsoGiveCode()
    {
        var f = new MfaFlow();
        f.ActiveFactor();

        await StepUp(f, code: "123456");

        Assert.True(Assert.Single(_tokens.Issued).Mfa);
        Assert.Equal(FixedClock.T0, f.Session.MfaVerifiedAt);
    }

    [Fact]
    public async Task MfaCodeRequired()
    {
        var f = new MfaFlow();
        f.ActiveFactor();

        await Expect.Failure(() => StepUp(f), "MFA_CODE_REQUIRED");
        Assert.Empty(_tokens.Issued);
    }

    [Fact, UnitCase("FN-051-01", "UTCID04", "A", Pre = "Signed in (a stolen access token is enough to get here)", Input = "wrong password", Return = "No proof",
        Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public async Task FN051_01_UTCID04_WrongPasswordGivesNothing()
    {
        await Expect.Failure(() => StepUp(new MfaFlow(), password: "wrong"), "CURRENT_PASSWORD_INVALID");
        Assert.Empty(_tokens.Issued);
    }

    [Fact]
    public async Task UnknownPurpose()
    {
        await Expect.Failure(() => StepUp(new MfaFlow(), purpose: "delete-everything"), "STEP_UP_PURPOSE_INVALID");
        Assert.Empty(_tokens.Issued);
    }

    [Fact]
    public async Task ProofIsNotAnAccessToken()
    {
        var keys = new Keys();
        var options = new JwtOptions { Issuer = "iam", Audience = "bizconnect-api" };
        var account = Guid.NewGuid();
        var proof = new JwtStepUpTokenService(keys, options).Issue(account, Guid.NewGuid(), StepUpPurposes.PayoutAccount, true, DateTimeOffset.UtcNow);
        var handler = new JsonWebTokenHandler();
        TokenValidationParameters Parameters(string audience, string type) => new()
        {
            ValidIssuer = "iam", ValidAudience = audience, IssuerSigningKey = keys.PublicKey, ValidTypes = [type], ValidAlgorithms = [SecurityAlgorithms.RsaSha256]
        };

        var asProof = await handler.ValidateTokenAsync(proof.Token, Parameters(JwtStepUpTokenService.Audience, JwtStepUpTokenService.TokenType));
        var asAccess = await handler.ValidateTokenAsync(proof.Token, Parameters("bizconnect-api", "JWT"));

        Assert.True(asProof.IsValid);
        Assert.False(asAccess.IsValid);
        var token = (JsonWebToken)asProof.SecurityToken;
        Assert.Equal((account.ToString("D"), StepUpPurposes.PayoutAccount), (token.Subject, token.GetClaim("purpose").Value));
        Assert.InRange((token.ValidTo - token.IssuedAt).TotalMinutes, 4.9, 5.1);
    }
}
