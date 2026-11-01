using System.Net;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>FN-002 sign-in/sign-out/initial password, FN-006 sessions and devices.</summary>
public sealed partial class AuthenticationTests
{
    private readonly IamHarness _h = new();
    private static readonly IPAddress Ip = IPAddress.Loopback;
    private static LoginRequest Login(string email = "owner@bizconnect.test", string password = "Password1!", LoginDevice? device = null)
        => new() { Email = email, Password = password, Device = device };

    // FN-002-01 Sign in and complete additional authentication
    [Fact, UnitCase("FN-002-01", "UTCID01", "N", Pre = "ACTIVE verified account, MFA not required", Input = "email=owner@bizconnect.test; password=Password1!",
        Return = "TokenPair (access + refresh) for a new session", Log = "AccountLoggedIn")]
    public async Task FN002_01_UTCID01_Login_ValidCredentials_IssuesTokens()
    {
        _h.Accounts.Seed();
        var result = Assert.IsType<TokenPair>(await _h.Authentication().LoginAsync(Login(), Ip));
        Assert.StartsWith("jwt-", result.AccessToken);
        Assert.Single(_h.Auth.Sessions);
        Assert.Contains("AccountLoggedIn", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-002-01", "UTCID02", "A", Pre = "ACTIVE account", Input = "password=Wrong1!x",
        Return = "No session; FailedLoginCount = 1", Exception = "IamException INVALID_CREDENTIALS")]
    public async Task FN002_01_UTCID02_Login_WrongPassword_CountsFailure()
    {
        var account = _h.Accounts.Seed();
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Authentication().LoginAsync(Login(password: "Wrong1!x"), Ip));
        Assert.Equal("INVALID_CREDENTIALS", ex.Code);
        Assert.Equal(1, _h.Accounts.States[account.AccountId].FailedLoginCount);
        Assert.Empty(_h.Auth.Sessions);
    }

    [Fact, UnitCase("FN-002-01", "UTCID03", "B", Pre = "ACTIVE account with 4 failed attempts (threshold 5)", Input = "5th wrong password",
        Return = "Account locked for 15 minutes", Exception = "IamException INVALID_CREDENTIALS", Log = "AccountTemporarilyLocked")]
    public async Task FN002_01_UTCID03_Login_FifthFailure_LocksAccount()
    {
        var account = _h.Accounts.Seed();
        _h.Accounts.States[account.AccountId].FailedLoginCount = 4;
        await Assert.ThrowsAsync<IamException>(() => _h.Authentication().LoginAsync(Login(password: "Wrong1!x"), Ip));
        Assert.Equal(FixedClock.T0.AddMinutes(15), _h.Accounts.States[account.AccountId].LockedUntil);
        Assert.Contains("AccountTemporarilyLocked", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-002-01", "UTCID04", "A", Pre = "Account locked until T0+10 min", Input = "correct password",
        Return = "No session", Exception = "IamException ACCOUNT_TEMPORARILY_LOCKED")]
    public async Task FN002_01_UTCID04_Login_WhileLocked_Rejected()
    {
        var account = _h.Accounts.Seed();
        _h.Accounts.States[account.AccountId].LockedUntil = FixedClock.T0.AddMinutes(10);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Authentication().LoginAsync(Login(), Ip));
        Assert.Equal("ACCOUNT_TEMPORARILY_LOCKED", ex.Code);
    }

    [Fact, UnitCase("FN-002-01", "UTCID05", "A", Pre = "SUSPENDED account", Input = "correct password",
        Return = "No session", Exception = "IamException ACCOUNT_SUSPENDED")]
    public async Task FN002_01_UTCID05_Login_Suspended_Rejected()
    {
        _h.Accounts.Seed(status: AccountStatus.SUSPENDED);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Authentication().LoginAsync(Login(), Ip));
        Assert.Equal("ACCOUNT_SUSPENDED", ex.Code);
    }

    [Fact, UnitCase("FN-002-01", "UTCID06", "N", Pre = "ACTIVE account with MFA enabled", Input = "correct password",
        Return = "MFA_VERIFY challenge, pending session (no tokens)")]
    public async Task FN002_01_UTCID06_Login_MfaRequired_ReturnsChallenge()
    {
        _h.Accounts.Seed();
        _h.Requirement.Decision = new MfaDecision(MfaRequirement.ChallengeRequired, false);
        var result = Assert.IsType<MfaChallengeResult>(await _h.Authentication().LoginAsync(Login(), Ip));
        Assert.Equal("MFA_VERIFY", result.AuthenticationStatus);
    }

    [Fact, UnitCase("FN-002-01", "UTCID07", "A", Pre = "No account with this email", Input = "email=ghost@bizconnect.test",
        Return = "Dummy hash executed (same timing)", Exception = "IamException INVALID_CREDENTIALS")]
    public async Task FN002_01_UTCID07_Login_UnknownEmail_SameError()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Authentication().LoginAsync(Login("ghost@bizconnect.test"), Ip));
        Assert.Equal("INVALID_CREDENTIALS", ex.Code);
        Assert.Equal(1, _h.Dummy.Calls);
    }

    [Fact, UnitCase("FN-002-01", "UTCID08", "N", Pre = "Valid refresh token of an active session", Input = "refresh token",
        Return = "New TokenPair; parent token consumed")]
    public async Task FN002_01_UTCID08_Refresh_ValidToken_Rotates()
    {
        _h.Accounts.Seed();
        var service = _h.Authentication();
        var pair = Assert.IsType<TokenPair>(await service.LoginAsync(Login(), Ip));
        var next = await service.RefreshAsync(pair.RefreshToken);
        Assert.NotEqual(pair.RefreshToken, next.RefreshToken);
        Assert.NotNull(_h.Auth.Refresh[0].ConsumedAt);
    }

    [Fact, UnitCase("FN-002-01", "UTCID09", "A", Pre = "Refresh token already used once", Input = "same refresh token again",
        Return = "Session revoked (reuse detection)", Exception = "IamException INVALID_REFRESH_TOKEN", Log = "RefreshTokenReuseDetected")]
    public async Task FN002_01_UTCID09_Refresh_Reused_RevokesSession()
    {
        _h.Accounts.Seed();
        var service = _h.Authentication();
        var pair = Assert.IsType<TokenPair>(await service.LoginAsync(Login(), Ip));
        await service.RefreshAsync(pair.RefreshToken);
        var ex = await Assert.ThrowsAsync<IamException>(() => service.RefreshAsync(pair.RefreshToken));
        Assert.Equal("INVALID_REFRESH_TOKEN", ex.Code);
        Assert.NotNull(_h.Auth.Sessions[pair.SessionId].RevokedAt);
        Assert.Contains("RefreshTokenReuseDetected", _h.Accounts.EventTypes);
    }

    // FN-002-02 Sign out of current session or all sessions
    [Fact, UnitCase("FN-002-02", "UTCID01", "N", Pre = "Account with 2 open sessions", Input = "logout of session S1",
        Return = "Only S1 revoked", Log = "SessionRevoked")]
    public async Task FN002_02_UTCID01_Logout_CurrentSession_RevokesOnlyIt()
    {
        var account = _h.Accounts.Seed();
        var s1 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        var s2 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        await _h.Authentication().LogoutAsync(account.AccountId, s1.SessionId);
        Assert.NotNull(s1.RevokedAt);
        Assert.Null(s2.RevokedAt);
        Assert.Contains("SessionRevoked", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-002-02", "UTCID02", "N", Pre = "Account with 2 open sessions", Input = "logout all",
        Return = "Both sessions revoked", Log = "AllSessionsRevoked")]
    public async Task FN002_02_UTCID02_LogoutAll_RevokesEverySession()
    {
        var account = _h.Accounts.Seed();
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        await _h.Authentication().LogoutAllAsync(account.AccountId);
        Assert.All(_h.Auth.Sessions.Values, s => Assert.NotNull(s.RevokedAt));
        Assert.Contains("AllSessionsRevoked", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-002-02", "UTCID03", "A", Pre = "Session belongs to another account", Input = "logout of foreign session id",
        Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public async Task FN002_02_UTCID03_Logout_ForeignSession_NotFound()
    {
        var me = _h.Accounts.Seed();
        var other = _h.Accounts.Seed("other@bizconnect.test");
        var foreign = _h.Auth.OpenSession(other.AccountId, FixedClock.T0);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Authentication().LogoutAsync(me.AccountId, foreign.SessionId));
        Assert.Equal("RESOURCE_NOT_FOUND", ex.Code);
        Assert.Null(foreign.RevokedAt);
    }

    [Fact, UnitCase("FN-002-02", "UTCID04", "B", Pre = "Session already revoked", Input = "logout of the same session again",
        Return = "No error, no new event (idempotent)")]
    public async Task FN002_02_UTCID04_Logout_AlreadyRevoked_Idempotent()
    {
        var account = _h.Accounts.Seed();
        var s = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        s.RevokedAt = FixedClock.T0.AddMinutes(-1);
        await _h.Authentication().LogoutAsync(account.AccountId, s.SessionId);
        Assert.Empty(_h.Accounts.Events);
    }

    // FN-002-03 Complete initial password
    private (Account Account, Session Session) PendingInitial()
    {
        var account = _h.Accounts.Seed(mustChange: true, source: AccountCreationSource.INVITATION, password: "Temp1!aaaa");
        var session = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Challenges.Identity = new MfaChallengeIdentity(account.AccountId, session.SessionId, _h.Accounts.States[account.AccountId].SecurityStamp, "PASSWORD_CHANGE");
        return (account, session);
    }

    [Fact, UnitCase("FN-002-03", "UTCID01", "N", Pre = "Invited account flagged MustChangePassword with PASSWORD_CHANGE challenge",
        Input = "challenge token; newPassword=MyOwn2@pass", Return = "Password replaced; MustChangePassword=false; sessions revoked", Log = "PasswordChanged")]
    public async Task FN002_03_UTCID01_CompleteInitialPassword_Valid_ClearsFlag()
    {
        var (account, _) = PendingInitial();
        await _h.InitialPassword().CompleteAsync(new InitialPasswordRequest { ChallengeToken = "challenge:PASSWORD_CHANGE", NewPassword = "MyOwn2@pass" });
        Assert.False(_h.Accounts.Credentials[account.AccountId].MustChangePassword);
        Assert.Equal("H:MyOwn2@pass", _h.Accounts.Credentials[account.AccountId].PasswordHash);
    }

    [Fact, UnitCase("FN-002-03", "UTCID02", "A", Pre = "Pending initial password", Input = "newPassword equal to the temporary password",
        Return = "Flag still set", Exception = "IamException PASSWORD_UNCHANGED")]
    public async Task FN002_03_UTCID02_CompleteInitialPassword_SameAsTemporary_Rejected()
    {
        var (account, _) = PendingInitial();
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.InitialPassword().CompleteAsync(
            new InitialPasswordRequest { ChallengeToken = "challenge:PASSWORD_CHANGE", NewPassword = "Temp1!aaaa" }));
        Assert.Equal("PASSWORD_UNCHANGED", ex.Code);
        Assert.True(_h.Accounts.Credentials[account.AccountId].MustChangePassword);
    }

    [Fact, UnitCase("FN-002-03", "UTCID03", "B", Pre = "Pending session idle expiry = T0", Input = "valid challenge at T0",
        Return = "Password unchanged", Exception = "IamException MFA_CHALLENGE_INVALID")]
    public async Task FN002_03_UTCID03_CompleteInitialPassword_ExpiredSession_Rejected()
    {
        var (_, session) = PendingInitial();
        session.IdleExpiresAt = FixedClock.T0;
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.InitialPassword().CompleteAsync(
            new InitialPasswordRequest { ChallengeToken = "challenge:PASSWORD_CHANGE", NewPassword = "MyOwn2@pass" }));
        Assert.Equal("MFA_CHALLENGE_INVALID", ex.Code);
    }

    [Fact, UnitCase("FN-002-03", "UTCID04", "A", Pre = "Challenge issued for MFA_VERIFY", Input = "token of another purpose",
        Return = "Password unchanged", Exception = "IamException MFA_CHALLENGE_INVALID")]
    public async Task FN002_03_UTCID04_CompleteInitialPassword_WrongPurpose_Rejected()
    {
        PendingInitial();
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.InitialPassword().CompleteAsync(
            new InitialPasswordRequest { ChallengeToken = "challenge:MFA_VERIFY", NewPassword = "MyOwn2@pass" }));
        Assert.Equal("MFA_CHALLENGE_INVALID", ex.Code);
    }

    // FN-006-01 View sessions and devices
    [Fact, UnitCase("FN-006-01", "UTCID01", "N", Pre = "Account with 2 active sessions and 1 revoked", Input = "page=1; size=20; current=S1",
        Return = "2 sessions, S1 marked IsCurrent")]
    public async Task FN006_01_UTCID01_Sessions_ListsActiveOnly()
    {
        var account = _h.Accounts.Seed();
        var s1 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0).RevokedAt = FixedClock.T0;
        var list = await _h.Authentication().SessionsAsync(account.AccountId, s1.SessionId);
        Assert.Equal(2, list.Count);
        Assert.True(list.Single(s => s.SessionId == s1.SessionId).IsCurrent);
    }

    [Fact, UnitCase("FN-006-01", "UTCID02", "B", Pre = "Account with sessions", Input = "page=1; size=101 (max 100)",
        Return = "No list", Exception = "IamException INVALID_PAGINATION")]
    public async Task FN006_01_UTCID02_Sessions_PageSizeOverLimit_Rejected()
    {
        var account = _h.Accounts.Seed();
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Authentication().SessionsAsync(account.AccountId, Guid.NewGuid(), default, 1, 101));
        Assert.Equal("INVALID_PAGINATION", ex.Code);
    }

    [Fact, UnitCase("FN-006-01", "UTCID03", "N", Pre = "Account with one device signed in", Input = "page=1; size=20",
        Return = "1 device with its name and platform")]
    public async Task FN006_01_UTCID03_Devices_ListsOwnDevices()
    {
        _h.Accounts.Seed();
        var service = _h.Authentication();
        await service.LoginAsync(Login(device: new LoginDevice { Identifier = "device-1", Name = "Pixel 8", Platform = "Android" }), Ip);
        var devices = await service.DevicesAsync(_h.Accounts.Accounts.Keys.Single());
        Assert.Equal("Pixel 8", Assert.Single(devices).DeviceName);
    }

    // FN-006-02 Revoke session or device
    [Fact, UnitCase("FN-006-02", "UTCID01", "N", Pre = "Account signed in on device D1", Input = "revoke device D1",
        Return = "Device RevokedAt=T0; its sessions revoked", Log = "DeviceRevoked")]
    public async Task FN006_02_UTCID01_RevokeDevice_RevokesDeviceAndSessions()
    {
        _h.Accounts.Seed();
        var service = _h.Authentication();
        var pair = Assert.IsType<TokenPair>(await service.LoginAsync(Login(device: new LoginDevice { Identifier = "device-1" }), Ip));
        var device = _h.Auth.Devices.Values.Single();
        await service.RevokeDeviceAsync(device.AccountId, device.DeviceId);
        Assert.Equal(FixedClock.T0, device.RevokedAt);
        Assert.NotNull(_h.Auth.Sessions[pair.SessionId].RevokedAt);
        Assert.Contains("DeviceRevoked", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-006-02", "UTCID02", "A", Pre = "Device D1 revoked", Input = "sign in again from D1",
        Return = "No session", Exception = "IamException DEVICE_REVOKED")]
    public async Task FN006_02_UTCID02_LoginFromRevokedDevice_Rejected()
    {
        _h.Accounts.Seed();
        var service = _h.Authentication();
        await service.LoginAsync(Login(device: new LoginDevice { Identifier = "device-1" }), Ip);
        var device = _h.Auth.Devices.Values.Single();
        await service.RevokeDeviceAsync(device.AccountId, device.DeviceId);
        var ex = await Assert.ThrowsAsync<IamException>(() => service.LoginAsync(Login(device: new LoginDevice { Identifier = "device-1" }), Ip));
        Assert.Equal("DEVICE_REVOKED", ex.Code);
    }

    [Fact, UnitCase("FN-006-02", "UTCID03", "A", Pre = "Device belongs to another account", Input = "revoke foreign device id",
        Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public async Task FN006_02_UTCID03_RevokeForeignDevice_NotFound()
    {
        var me = _h.Accounts.Seed();
        var other = _h.Accounts.Seed("other@bizconnect.test");
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = other.AccountId, DeviceIdentifierHash = [1], FirstSeenAt = FixedClock.T0 };
        _h.Auth.Add(device);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Authentication().RevokeDeviceAsync(me.AccountId, device.DeviceId));
        Assert.Equal("RESOURCE_NOT_FOUND", ex.Code);
        Assert.Null(device.RevokedAt);
    }

    [Fact, UnitCase("FN-006-02", "UTCID04", "N", Pre = "Account with session S2 on another browser", Input = "revoke session S2",
        Return = "S2 revoked", Log = "SessionRevoked")]
    public async Task FN006_02_UTCID04_RevokeSession_RevokesIt()
    {
        var account = _h.Accounts.Seed();
        var s2 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        await _h.Authentication().RevokeSessionAsync(account.AccountId, s2.SessionId);
        Assert.Equal(FixedClock.T0, s2.RevokedAt);
    }
}
