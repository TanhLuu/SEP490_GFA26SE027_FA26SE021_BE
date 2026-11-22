using System.Text;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmTotp;
using BizConnect.IAM.Application.Features.Mfa.Commands.DisableTotp;
using BizConnect.IAM.Application.Features.Mfa.Commands.RegenerateRecoveryCodes;
using BizConnect.IAM.Application.Features.Mfa.Commands.ReverifyMfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.SetupTotp;
using BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaLogin;
using BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaRecovery;
using BizConnect.IAM.Domain.Entities;

namespace BizConnect.IAM.UnitTests.Common;

/// <summary>A signed-in account and the MFA handlers it uses. TOTP code "123456" is valid at T0, "654321" in the next window.</summary>
public sealed class MfaFlow
{
    public readonly IamHarness H = new();
    public readonly Account Account;
    public readonly Session Session;
    private readonly MfaActions _mfa;

    public MfaFlow(bool recentMfa = false)
    {
        Account = H.Accounts.Seed();
        Session = H.Auth.OpenSession(Account.AccountId, FixedClock.T0, recentMfa);
        _mfa = H.MfaActions();
    }

    public Guid Id => Account.AccountId;

    public MfaFactor ActiveFactor() => H.Mfa.SeedActive(Id, FixedClock.T0);

    public void RecoveryCode(MfaFactor factor, string code, DateTimeOffset? usedAt = null) => H.Mfa.Add(new MfaRecoveryCode
        { RecoveryCodeId = Guid.NewGuid(), FactorId = factor.FactorId, CodeHash = Encoding.UTF8.GetBytes("rc:" + code), CreatedAt = FixedClock.T0, UsedAt = usedAt });

    /// <summary>The sign-in step stopped at an MFA_VERIFY challenge for this session.</summary>
    public void ChallengeIssued() =>
        H.Challenges.Identity = new MfaChallengeIdentity(Id, Session.SessionId, H.Accounts.States[Id].SecurityStamp, "MFA_VERIFY");

    public Task<MfaSetupResult> Setup(string password = "Password1!", bool reset = false) =>
        new SetupTotpCommandHandler(_mfa, H.Mfa).Handle(new(Id, Session.SessionId, new MfaPasswordRequest { CurrentPassword = password }, reset), default);

    public Task<MfaRecoveryResult> Confirm(Guid factor, string code, bool reset = false) =>
        new ConfirmTotpCommandHandler(_mfa, H.Mfa, H.Accounts).Handle(new(Id, Session.SessionId, new MfaConfirmRequest { FactorId = factor, Code = code }, reset), default);

    public Task<TokenPair> VerifyLogin(string code) =>
        new VerifyMfaLoginCommandHandler(_mfa).Handle(new(new MfaChallengeRequest { ChallengeToken = "challenge:MFA_VERIFY", Code = code }), default);

    public Task<TokenPair> VerifyRecovery(string code) =>
        new VerifyMfaRecoveryCommandHandler(_mfa).Handle(new(new MfaRecoveryRequest { ChallengeToken = "challenge:MFA_VERIFY", RecoveryCode = code }), default);

    public Task Reverify(string code) => new ReverifyMfaCommandHandler(_mfa, H.Mfa).Handle(new(Id, Session.SessionId, new MfaCodeRequest { Code = code }), default);

    public Task<MfaRecoveryResult> Regenerate(string password = "Password1!") =>
        new RegenerateRecoveryCodesCommandHandler(_mfa, H.Mfa).Handle(new(Id, Session.SessionId, new MfaPasswordRequest { CurrentPassword = password }), default);

    public Task Disable(string password = "Password1!") =>
        new DisableTotpCommandHandler(_mfa, H.Mfa, H.Requirement, H.Accounts).Handle(new(Id, Session.SessionId, new MfaPasswordRequest { CurrentPassword = password }), default);
}
