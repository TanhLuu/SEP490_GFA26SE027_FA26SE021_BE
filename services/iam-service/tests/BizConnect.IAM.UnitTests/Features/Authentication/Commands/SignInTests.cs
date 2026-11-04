using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authentication.Commands.CompleteInitialPassword;
using BizConnect.IAM.Application.Features.Authentication.Commands.Logout;
using BizConnect.IAM.Application.Features.Authentication.Commands.LogoutAll;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using static BizConnect.IAM.UnitTests.Common.AuthFlow;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands;

public sealed class SignInTests
{
    private readonly IamHarness _h = new();

    // FN-002-01 Sign in and complete additional authentication
    [Fact, UnitCase("FN-002-01", "UTCID01", "N", Pre = "ACTIVE verified account, MFA not required", Input = "owner@bizconnect.test / Password1!",
        Return = "Access and refresh tokens for a new session", Log = "AccountLoggedIn")]
    public async Task FN002_01_UTCID01_SignsIn()
    {
        _h.Accounts.Seed();

        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials()));

        Assert.StartsWith("jwt-", pair.AccessToken);
        Assert.Single(_h.Auth.Sessions);
    }

    [Fact, UnitCase("FN-002-01", "UTCID02", "A", Pre = "ACTIVE account", Input = "wrong password", Return = "No session; 1 failed attempt counted", Exception = "IamException INVALID_CREDENTIALS")]
    public async Task FN002_01_UTCID02_WrongPasswordIsCounted()
    {
        var account = _h.Accounts.Seed();

        await Expect.Failure(() => _h.Login(Credentials(password: "Wrong1!x")), "INVALID_CREDENTIALS");
        Assert.Equal(1, _h.Accounts.States[account.AccountId].FailedLoginCount);
        Assert.Empty(_h.Auth.Sessions);
    }

    [Fact, UnitCase("FN-002-01", "UTCID03", "B", Pre = "4 failed attempts (lock at 5)", Input = "5th wrong password", Return = "Account locked for 15 minutes",
        Exception = "IamException INVALID_CREDENTIALS", Log = "AccountTemporarilyLocked")]
    public async Task FN002_01_UTCID03_FifthFailureLocks()
    {
        var account = _h.Accounts.Seed();
        _h.Accounts.States[account.AccountId].FailedLoginCount = 4;

        await Expect.Failure(() => _h.Login(Credentials(password: "Wrong1!x")), "INVALID_CREDENTIALS");
        Assert.Equal(FixedClock.T0.AddMinutes(15), _h.Accounts.States[account.AccountId].LockedUntil);
    }

    [Fact, UnitCase("FN-002-01", "UTCID04", "A", Pre = "Account locked until T0+10 min", Input = "correct password", Return = "Refused", Exception = "IamException ACCOUNT_TEMPORARILY_LOCKED")]
    public Task FN002_01_UTCID04_LockedAccountIsRefused()
    {
        _h.Accounts.States[_h.Accounts.Seed().AccountId].LockedUntil = FixedClock.T0.AddMinutes(10);
        return Expect.Failure(() => _h.Login(Credentials()), "ACCOUNT_TEMPORARILY_LOCKED");
    }

    [Fact, UnitCase("FN-002-01", "UTCID05", "A", Pre = "SUSPENDED account", Input = "correct password", Return = "Refused", Exception = "IamException ACCOUNT_SUSPENDED")]
    public Task FN002_01_UTCID05_SuspendedAccountIsRefused()
    {
        _h.Accounts.Seed(status: AccountStatus.SUSPENDED);
        return Expect.Failure(() => _h.Login(Credentials()), "ACCOUNT_SUSPENDED");
    }

    [Fact, UnitCase("FN-002-01", "UTCID06", "N", Pre = "ACTIVE account that must use MFA", Input = "correct password", Return = "MFA challenge instead of tokens")]
    public async Task FN002_01_UTCID06_MfaAccountGetsChallenge()
    {
        _h.Accounts.Seed();
        _h.Requirement.Decision = new MfaDecision(MfaRequirement.ChallengeRequired, false);

        Assert.Equal("MFA_VERIFY", Assert.IsType<MfaChallengeResult>(await _h.Login(Credentials())).AuthenticationStatus);
    }

    [Fact, UnitCase("FN-002-01", "UTCID07", "N", Pre = "Valid refresh token of an open session", Input = "refresh", Return = "New token pair; old refresh token used up")]
    public async Task FN002_01_UTCID07_RefreshRotatesToken()
    {
        _h.Accounts.Seed();
        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials()));

        var next = await _h.Refresh(pair.RefreshToken);

        Assert.NotEqual(pair.RefreshToken, next.RefreshToken);
        Assert.NotNull(_h.Auth.Refresh[0].ConsumedAt);
    }

    [Fact, UnitCase("FN-002-01", "UTCID08", "A", Pre = "Refresh token already used once", Input = "same refresh token again", Return = "Refused (replay)", Exception = "IamException INVALID_REFRESH_TOKEN")]
    public async Task FN002_01_UTCID08_RefreshTokenWorksOnce()
    {
        _h.Accounts.Seed();
        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials()));
        await _h.Refresh(pair.RefreshToken);

        await Expect.Failure(() => _h.Refresh(pair.RefreshToken), "INVALID_REFRESH_TOKEN");
    }

    // FN-002-02 Sign out of current session or all sessions
    [Fact, UnitCase("FN-002-02", "UTCID01", "N", Pre = "Account with 2 open sessions", Input = "sign out of S1", Return = "Only S1 closed", Log = "SessionRevoked")]
    public async Task FN002_02_UTCID01_SignOutClosesCurrentSessionOnly()
    {
        var account = _h.Accounts.Seed();
        var s1 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        var s2 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);

        await new LogoutCommandHandler(_h.SessionActions()).Handle(new(account.AccountId, s1.SessionId), default);

        Assert.NotNull(s1.RevokedAt);
        Assert.Null(s2.RevokedAt);
    }

    [Fact, UnitCase("FN-002-02", "UTCID02", "N", Pre = "Account with 2 open sessions", Input = "sign out everywhere", Return = "All sessions closed")]
    public async Task FN002_02_UTCID02_SignOutEverywhere()
    {
        var account = _h.Accounts.Seed();
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0);

        await new LogoutAllCommandHandler(_h.SessionActions()).Handle(new(account.AccountId), default);

        Assert.All(_h.Auth.Sessions.Values, s => Assert.NotNull(s.RevokedAt));
    }

    [Fact, UnitCase("FN-002-02", "UTCID03", "A", Pre = "Session belongs to another account", Input = "sign out of that session", Return = "Not found", Exception = "IamException RESOURCE_NOT_FOUND")]
    public Task FN002_02_UTCID03_CannotCloseSomeoneElsesSession()
    {
        var me = _h.Accounts.Seed();
        var foreign = _h.Auth.OpenSession(_h.Accounts.Seed("other@bizconnect.test").AccountId, FixedClock.T0);
        return Expect.Failure(() => new LogoutCommandHandler(_h.SessionActions()).Handle(new(me.AccountId, foreign.SessionId), default), "RESOURCE_NOT_FOUND");
    }

    // FN-002-03 Complete initial password
    private (Account Account, Session Session) PendingInitial()
    {
        var account = _h.Accounts.Seed(mustChange: true, source: AccountCreationSource.INVITATION, password: "Temp1!aaaa");
        var session = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Challenges.Identity = new MfaChallengeIdentity(account.AccountId, session.SessionId, _h.Accounts.States[account.AccountId].SecurityStamp, "PASSWORD_CHANGE");
        return (account, session);
    }

    private Task CompleteInitial(string password) =>
        new CompleteInitialPasswordCommandHandler(_h.Accounts, _h.Auth, _h.Challenges, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new InitialPasswordRequest { ChallengeToken = "challenge:PASSWORD_CHANGE", NewPassword = password }), default);

    [Fact, UnitCase("FN-002-03", "UTCID01", "N", Pre = "Invited account must change its temporary password", Input = "new password MyOwn2@pass",
        Return = "Password replaced; no longer must change it", Log = "PasswordChanged")]
    public async Task FN002_03_UTCID01_SetsOwnPassword()
    {
        var (account, _) = PendingInitial();

        await CompleteInitial("MyOwn2@pass");

        Assert.False(_h.Accounts.Credentials[account.AccountId].MustChangePassword);
        Assert.Equal("H:MyOwn2@pass", _h.Accounts.Credentials[account.AccountId].PasswordHash);
    }

    [Fact, UnitCase("FN-002-03", "UTCID02", "A", Pre = "Must change temporary password", Input = "new password equal to the temporary one", Return = "Unchanged",
        Exception = "IamException PASSWORD_UNCHANGED")]
    public async Task FN002_03_UTCID02_TemporaryPasswordCannotBeKept()
    {
        var (account, _) = PendingInitial();

        await Expect.Failure(() => CompleteInitial("Temp1!aaaa"), "PASSWORD_UNCHANGED");
        Assert.True(_h.Accounts.Credentials[account.AccountId].MustChangePassword);
    }

    [Fact, UnitCase("FN-002-03", "UTCID03", "B", Pre = "Pending session idles out at T0", Input = "valid challenge at T0", Return = "Refused", Exception = "IamException MFA_CHALLENGE_INVALID")]
    public Task FN002_03_UTCID03_ExpiredSessionIsRefused()
    {
        PendingInitial().Session.IdleExpiresAt = FixedClock.T0;
        return Expect.Failure(() => CompleteInitial("MyOwn2@pass"), "MFA_CHALLENGE_INVALID");
    }

    [Fact, UnitCase("FN-002-01", "UTCID09", "A", Pre = "Any state", Input = "email 'not-an-email'", Return = "Same error as a wrong password; dummy hash still computed",
        Exception = "IamException INVALID_CREDENTIALS")]
    public async Task FN002_01_UTCID09_MalformedEmailGivesSameError()
    {
        await Expect.Failure(() => _h.Login(Credentials("not-an-email")), "INVALID_CREDENTIALS");
        Assert.Equal(1, _h.Dummy.Calls);
    }

    [Fact, UnitCase("FN-002-01", "UTCID10", "A", Pre = "Account PENDING_VERIFICATION", Input = "correct password", Return = "No session", Exception = "IamException EMAIL_VERIFICATION_REQUIRED")]
    public Task FN002_01_UTCID10_UnverifiedAccountIsRefused()
    {
        _h.Accounts.Seed(status: AccountStatus.PENDING_VERIFICATION, verified: false);
        return Expect.Failure(() => _h.Login(Credentials()), "EMAIL_VERIFICATION_REQUIRED");
    }

    [Fact, UnitCase("FN-002-01", "UTCID11", "A", Pre = "Account DEACTIVATED", Input = "correct password", Return = "No session", Exception = "IamException ACCOUNT_DEACTIVATED")]
    public Task FN002_01_UTCID11_DeactivatedAccountIsRefused()
    {
        _h.Accounts.Seed(status: AccountStatus.DEACTIVATED);
        return Expect.Failure(() => _h.Login(Credentials()), "ACCOUNT_DEACTIVATED");
    }

    [Fact, UnitCase("FN-002-01", "UTCID12", "B", Pre = "Account locked until exactly T0", Input = "correct password at T0", Return = "Signed in (lock has ended)")]
    public async Task FN002_01_UTCID12_LockEndingNowAllowsSignIn()
    {
        _h.Accounts.States[_h.Accounts.Seed().AccountId].LockedUntil = FixedClock.T0;

        Assert.IsType<TokenPair>(await _h.Login(Credentials()));
    }
}
