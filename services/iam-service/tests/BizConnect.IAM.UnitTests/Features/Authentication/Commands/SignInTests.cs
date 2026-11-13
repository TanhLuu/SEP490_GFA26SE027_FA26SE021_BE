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

    [Fact, UnitCase("FN-002-01", "UTCID06", "B", Pre = "4 failed attempts (lock at 5)", Input = "5th wrong password", Return = "Account locked for 15 minutes",
        Exception = "IamException INVALID_CREDENTIALS", Log = "AccountTemporarilyLocked")]
    public async Task FN002_01_UTCID06_FifthFailureLocks()
    {
        var account = _h.Accounts.Seed();
        _h.Accounts.States[account.AccountId].FailedLoginCount = 4;

        await Expect.Failure(() => _h.Login(Credentials(password: "Wrong1!x")), "INVALID_CREDENTIALS");
        Assert.Equal(FixedClock.T0.AddMinutes(15), _h.Accounts.States[account.AccountId].LockedUntil);
    }

    [Fact, UnitCase("FN-002-01", "UTCID02", "A", Pre = "Account locked until T0+10 min", Input = "correct password", Return = "Refused", Exception = "IamException ACCOUNT_TEMPORARILY_LOCKED")]
    public Task FN002_01_UTCID02_LockedAccountIsRefused()
    {
        _h.Accounts.States[_h.Accounts.Seed().AccountId].LockedUntil = FixedClock.T0.AddMinutes(10);
        return Expect.Failure(() => _h.Login(Credentials()), "ACCOUNT_TEMPORARILY_LOCKED");
    }

    [Fact, UnitCase("FN-002-01", "UTCID03", "A", Pre = "SUSPENDED account", Input = "correct password", Return = "Refused", Exception = "IamException ACCOUNT_SUSPENDED")]
    public Task FN002_01_UTCID03_SuspendedAccountIsRefused()
    {
        _h.Accounts.Seed(status: AccountStatus.SUSPENDED);
        return Expect.Failure(() => _h.Login(Credentials()), "ACCOUNT_SUSPENDED");
    }

    [Fact, UnitCase("FN-002-01", "UTCID04", "A", Pre = "Refresh token already used once", Input = "same refresh token again", Return = "Refused (replay)", Exception = "IamException INVALID_REFRESH_TOKEN")]
    public async Task FN002_01_UTCID04_RefreshTokenWorksOnce()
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

    [Fact, UnitCase("FN-002-01", "UTCID05", "A", Pre = "Account PENDING_VERIFICATION", Input = "correct password", Return = "No session", Exception = "IamException EMAIL_VERIFICATION_REQUIRED")]
    public Task FN002_01_UTCID05_UnverifiedAccountIsRefused()
    {
        _h.Accounts.Seed(status: AccountStatus.PENDING_VERIFICATION, verified: false);
        return Expect.Failure(() => _h.Login(Credentials()), "EMAIL_VERIFICATION_REQUIRED");
    }

    [Fact, UnitCase("FN-002-01", "UTCID07", "A", Pre = "Account holds an administration role (SA/AA/staff)", Input = "correct password from the Business app (channel BUSINESS_MOBILE)",
        Return = "Refused before any MFA step or session", Exception = "IamException WEB_ONLY_ACCOUNT")]
    public async Task FN002_01_UTCID07_AdministratorIsRefusedOnBusinessApp()
    {
        _h.Accounts.Seed();
        _h.Requirement.Administrator = true;
        _h.Requirement.Decision = new(MfaRequirement.ChallengeRequired, true);

        await Expect.Failure(() => _h.Login(new() { Email = "owner@bizconnect.test", Password = "Password1!", Channel = "BUSINESS_MOBILE" }), "WEB_ONLY_ACCOUNT");
        Assert.Empty(_h.Auth.Sessions);
        Assert.Null(_h.Challenges.LastPurpose);
    }

}
