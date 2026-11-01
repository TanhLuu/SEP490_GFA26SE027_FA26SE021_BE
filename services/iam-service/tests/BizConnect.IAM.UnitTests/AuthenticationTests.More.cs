using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>Additional FN-002-01 and FN-006 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class AuthenticationTests
{
    private static async Task<string> Code(Func<Task> action) => (await Assert.ThrowsAsync<IamException>(action)).Code;

    // FN-002-01
    [Fact, UnitCase("FN-002-01", "UTCID10", "B", Pre = "ACTIVE account", Input = "password of 129 characters (max 128)",
        Return = "No session; no lookup", Exception = "IamException INVALID_CREDENTIALS")]
    public async Task FN002_01_UTCID10_Login_PasswordTooLong_Rejected()
    {
        var account = _h.Accounts.Seed();
        Assert.Equal("INVALID_CREDENTIALS", await Code(() => _h.Authentication().LoginAsync(Login(password: new string('P', 129)), Ip)));
        Assert.Equal(0, _h.Accounts.States[account.AccountId].FailedLoginCount);
    }

    [Fact, UnitCase("FN-002-01", "UTCID11", "A", Pre = "Any state", Input = "email='not-an-email'",
        Return = "Dummy hash executed; no session", Exception = "IamException INVALID_CREDENTIALS")]
    public async Task FN002_01_UTCID11_Login_MalformedEmail_SameError()
    {
        Assert.Equal("INVALID_CREDENTIALS", await Code(() => _h.Authentication().LoginAsync(Login("not-an-email"), Ip)));
        Assert.Equal(1, _h.Dummy.Calls);
    }

    [Fact, UnitCase("FN-002-01", "UTCID12", "A", Pre = "Account PENDING_VERIFICATION", Input = "correct password",
        Return = "No session", Exception = "IamException EMAIL_VERIFICATION_REQUIRED")]
    public async Task FN002_01_UTCID12_Login_PendingVerification_Rejected()
    {
        _h.Accounts.Seed(status: AccountStatus.PENDING_VERIFICATION, verified: false);
        Assert.Equal("EMAIL_VERIFICATION_REQUIRED", await Code(() => _h.Authentication().LoginAsync(Login(), Ip)));
    }

    [Fact, UnitCase("FN-002-01", "UTCID13", "A", Pre = "Account DEACTIVATED", Input = "correct password",
        Return = "No session", Exception = "IamException ACCOUNT_DEACTIVATED")]
    public async Task FN002_01_UTCID13_Login_Deactivated_Rejected()
    {
        _h.Accounts.Seed(status: AccountStatus.DEACTIVATED);
        Assert.Equal("ACCOUNT_DEACTIVATED", await Code(() => _h.Authentication().LoginAsync(Login(), Ip)));
    }

    [Fact, UnitCase("FN-002-01", "UTCID14", "A", Pre = "Account ACTIVE but email never verified", Input = "correct password",
        Return = "No session", Exception = "IamException EMAIL_VERIFICATION_REQUIRED")]
    public async Task FN002_01_UTCID14_Login_ActiveUnverified_Rejected()
    {
        _h.Accounts.Seed(verified: false);
        Assert.Equal("EMAIL_VERIFICATION_REQUIRED", await Code(() => _h.Authentication().LoginAsync(Login(), Ip)));
        Assert.DoesNotContain(_h.Auth.Sessions.Values, s => s.MfaVerifiedAt != null);
    }

    [Fact, UnitCase("FN-002-01", "UTCID15", "N", Pre = "Invited account with MustChangePassword", Input = "correct temporary password",
        Return = "PASSWORD_CHANGE challenge (no tokens)")]
    public async Task FN002_01_UTCID15_Login_MustChangePassword_ReturnsChallenge()
    {
        _h.Accounts.Seed(mustChange: true);
        var result = Assert.IsType<MfaChallengeResult>(await _h.Authentication().LoginAsync(Login(), Ip));
        Assert.Equal("PASSWORD_CHANGE", result.AuthenticationStatus);
    }

    [Fact, UnitCase("FN-002-01", "UTCID16", "A", Pre = "No refresh token with this value", Input = "well-formed 43-character refresh token",
        Return = "No token pair", Exception = "IamException INVALID_REFRESH_TOKEN")]
    public async Task FN002_01_UTCID16_Refresh_UnknownToken_Rejected()
        => Assert.Equal("INVALID_REFRESH_TOKEN", await Code(() => _h.Authentication().RefreshAsync(new string('r', 43))));

    [Fact, UnitCase("FN-002-01", "UTCID17", "B", Pre = "Account locked until exactly T0", Input = "correct password at T0",
        Return = "TokenPair issued (lock has ended)")]
    public async Task FN002_01_UTCID17_Login_LockEndsNow_Allowed()
    {
        var account = _h.Accounts.Seed();
        _h.Accounts.States[account.AccountId].LockedUntil = FixedClock.T0;
        Assert.IsType<TokenPair>(await _h.Authentication().LoginAsync(Login(), Ip));
    }

    // FN-006-01
    [Fact, UnitCase("FN-006-01", "UTCID04", "B", Pre = "Account with sessions", Input = "page=0",
        Return = "No list", Exception = "IamException INVALID_PAGINATION")]
    public async Task FN006_01_UTCID04_Sessions_PageZero_Rejected()
    {
        var account = _h.Accounts.Seed();
        Assert.Equal("INVALID_PAGINATION", await Code(() => _h.Authentication().SessionsAsync(account.AccountId, Guid.NewGuid(), default, 0, 20)));
    }

    [Fact, UnitCase("FN-006-01", "UTCID05", "B", Pre = "Account with sessions", Input = "size=0",
        Return = "No list", Exception = "IamException INVALID_PAGINATION")]
    public async Task FN006_01_UTCID05_Sessions_SizeZero_Rejected()
    {
        var account = _h.Accounts.Seed();
        Assert.Equal("INVALID_PAGINATION", await Code(() => _h.Authentication().SessionsAsync(account.AccountId, Guid.NewGuid(), default, 1, 0)));
    }

    [Fact, UnitCase("FN-006-01", "UTCID06", "B", Pre = "Account with 3 active sessions", Input = "page=1; size=100 (maximum)",
        Return = "3 sessions")]
    public async Task FN006_01_UTCID06_Sessions_MaximumSize_Listed()
    {
        var account = _h.Accounts.Seed();
        for (var i = 0; i < 3; i++) _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        Assert.Equal(3, (await _h.Authentication().SessionsAsync(account.AccountId, Guid.NewGuid(), default, 1, 100)).Count);
    }

    [Fact, UnitCase("FN-006-01", "UTCID07", "N", Pre = "Account with 2 active sessions", Input = "page=2; size=1",
        Return = "1 session; not marked current")]
    public async Task FN006_01_UTCID07_Sessions_SecondPage()
    {
        var account = _h.Accounts.Seed();
        var first = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        var page = await _h.Authentication().SessionsAsync(account.AccountId, first.SessionId, default, 2, 1);
        Assert.False(Assert.Single(page).IsCurrent);
    }

    [Fact, UnitCase("FN-006-01", "UTCID08", "A", Pre = "Another account has 2 sessions; mine has none", Input = "list my sessions",
        Return = "Empty list (other account's sessions hidden)")]
    public async Task FN006_01_UTCID08_Sessions_OtherAccountHidden()
    {
        var me = _h.Accounts.Seed();
        var other = _h.Accounts.Seed("other@bizconnect.test");
        _h.Auth.OpenSession(other.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(other.AccountId, FixedClock.T0);
        Assert.Empty(await _h.Authentication().SessionsAsync(me.AccountId, Guid.NewGuid()));
    }

    [Fact, UnitCase("FN-006-01", "UTCID09", "B", Pre = "Account with one device", Input = "devices page=1; size=101",
        Return = "No list", Exception = "IamException INVALID_PAGINATION")]
    public async Task FN006_01_UTCID09_Devices_SizeOverLimit_Rejected()
    {
        var account = _h.Accounts.Seed();
        Assert.Equal("INVALID_PAGINATION", await Code(() => _h.Authentication().DevicesAsync(account.AccountId, default, 1, 101)));
    }

    [Fact, UnitCase("FN-006-01", "UTCID10", "N", Pre = "Account with devices D1 (active) and D2 (revoked)", Input = "list devices",
        Return = "Only D1")]
    public async Task FN006_01_UTCID10_Devices_RevokedHidden()
    {
        var account = _h.Accounts.Seed();
        _h.Auth.Add(new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = [1], DeviceName = "D1", FirstSeenAt = FixedClock.T0 });
        _h.Auth.Add(new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = [2], DeviceName = "D2", FirstSeenAt = FixedClock.T0, RevokedAt = FixedClock.T0 });
        Assert.Equal("D1", Assert.Single(await _h.Authentication().DevicesAsync(account.AccountId)).DeviceName);
    }

    [Fact, UnitCase("FN-006-01", "UTCID11", "N", Pre = "Account signed in without device information", Input = "list devices",
        Return = "Empty device list")]
    public async Task FN006_01_UTCID11_Devices_NoneRecorded()
    {
        _h.Accounts.Seed();
        var service = _h.Authentication();
        await service.LoginAsync(Login(), Ip);
        Assert.Empty(await service.DevicesAsync(_h.Accounts.Accounts.Keys.Single()));
    }

    // FN-006-02
    [Fact, UnitCase("FN-006-02", "UTCID05", "A", Pre = "Session belongs to another account", Input = "revoke foreign session id",
        Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public async Task FN006_02_UTCID05_RevokeForeignSession_NotFound()
    {
        var me = _h.Accounts.Seed();
        var other = _h.Accounts.Seed("other@bizconnect.test");
        var foreign = _h.Auth.OpenSession(other.AccountId, FixedClock.T0);
        Assert.Equal("RESOURCE_NOT_FOUND", await Code(() => _h.Authentication().RevokeSessionAsync(me.AccountId, foreign.SessionId)));
        Assert.Null(foreign.RevokedAt);
    }

    [Fact, UnitCase("FN-006-02", "UTCID06", "A", Pre = "Account id does not exist", Input = "revoke a session",
        Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public async Task FN006_02_UTCID06_RevokeUnknownAccount_NotFound()
        => Assert.Equal("RESOURCE_NOT_FOUND", await Code(() => _h.Authentication().RevokeSessionAsync(Guid.NewGuid(), Guid.NewGuid())));

    [Fact, UnitCase("FN-006-02", "UTCID07", "B", Pre = "Device D1 already revoked", Input = "revoke D1 again",
        Return = "No error; no new event (idempotent)")]
    public async Task FN006_02_UTCID07_RevokeDevice_AlreadyRevoked_Idempotent()
    {
        var account = _h.Accounts.Seed();
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = [1], FirstSeenAt = FixedClock.T0, RevokedAt = FixedClock.T0.AddDays(-1) };
        _h.Auth.Add(device);
        await _h.Authentication().RevokeDeviceAsync(account.AccountId, device.DeviceId);
        Assert.Empty(_h.Accounts.Events);
        Assert.Equal(FixedClock.T0.AddDays(-1), device.RevokedAt);
    }

    [Fact, UnitCase("FN-006-02", "UTCID08", "N", Pre = "Sessions S1 on device D1 and S2 without device", Input = "revoke D1",
        Return = "S1 revoked; S2 still active")]
    public async Task FN006_02_UTCID08_RevokeDevice_KeepsOtherSessions()
    {
        var account = _h.Accounts.Seed();
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = [1], FirstSeenAt = FixedClock.T0 };
        _h.Auth.Add(device);
        var s1 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0, deviceId: device.DeviceId);
        var s2 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        await _h.Authentication().RevokeDeviceAsync(account.AccountId, device.DeviceId);
        Assert.NotNull(s1.RevokedAt);
        Assert.Null(s2.RevokedAt);
    }

    [Fact, UnitCase("FN-006-02", "UTCID09", "A", Pre = "Session revoked by the user", Input = "refresh with that session's refresh token",
        Return = "No token pair", Exception = "IamException INVALID_REFRESH_TOKEN")]
    public async Task FN006_02_UTCID09_RefreshAfterSessionRevoked_Rejected()
    {
        _h.Accounts.Seed();
        var service = _h.Authentication();
        var pair = Assert.IsType<TokenPair>(await service.LoginAsync(Login(), Ip));
        await service.RevokeSessionAsync(_h.Accounts.Accounts.Keys.Single(), pair.SessionId);
        Assert.Equal("INVALID_REFRESH_TOKEN", await Code(() => service.RefreshAsync(pair.RefreshToken)));
    }

    [Fact, UnitCase("FN-006-02", "UTCID10", "B", Pre = "Session already revoked", Input = "revoke the same session again",
        Return = "No error; no new event (idempotent)")]
    public async Task FN006_02_UTCID10_RevokeSession_AlreadyRevoked_Idempotent()
    {
        var account = _h.Accounts.Seed();
        var s = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        s.RevokedAt = FixedClock.T0.AddMinutes(-5);
        await _h.Authentication().RevokeSessionAsync(account.AccountId, s.SessionId);
        Assert.Empty(_h.Accounts.Events);
    }

    [Fact, UnitCase("FN-006-02", "UTCID11", "B", Pre = "ACTIVE account", Input = "sign in with device name of 151 characters (max 150)",
        Return = "No session", Exception = "IamException INVALID_DEVICE")]
    public async Task FN006_02_UTCID11_Login_DeviceNameTooLong_Rejected()
    {
        _h.Accounts.Seed();
        Assert.Equal("INVALID_DEVICE", await Code(() => _h.Authentication().LoginAsync(
            Login(device: new LoginDevice { Identifier = "device-1", Name = new string('n', 151) }), Ip)));
    }

    [Fact, UnitCase("FN-006-02", "UTCID12", "A", Pre = "Signed in on device D1; D1 revoked afterwards", Input = "refresh the session token",
        Return = "No token pair", Exception = "IamException INVALID_REFRESH_TOKEN")]
    public async Task FN006_02_UTCID12_RefreshAfterDeviceRevoked_Rejected()
    {
        _h.Accounts.Seed();
        var service = _h.Authentication();
        var pair = Assert.IsType<TokenPair>(await service.LoginAsync(Login(device: new LoginDevice { Identifier = "device-1" }), Ip));
        var device = _h.Auth.Devices.Values.Single();
        await service.RevokeDeviceAsync(device.AccountId, device.DeviceId);
        Assert.Equal("INVALID_REFRESH_TOKEN", await Code(() => service.RefreshAsync(pair.RefreshToken)));
    }
    [Fact, UnitCase("FN-006-02", "UTCID13", "A", Pre = "Account id does not exist", Input = "revoke a device",
        Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public async Task FN006_02_UTCID13_RevokeDevice_UnknownAccount_NotFound()
        => Assert.Equal("RESOURCE_NOT_FOUND", await Code(() => _h.Authentication().RevokeDeviceAsync(Guid.NewGuid(), Guid.NewGuid())));

    [Fact, UnitCase("FN-006-02", "UTCID14", "A", Pre = "Account has no device with this id", Input = "revoke random device id",
        Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public async Task FN006_02_UTCID14_RevokeDevice_UnknownDevice_NotFound()
    {
        var account = _h.Accounts.Seed();
        Assert.Equal("RESOURCE_NOT_FOUND", await Code(() => _h.Authentication().RevokeDeviceAsync(account.AccountId, Guid.NewGuid())));
    }

    [Fact, UnitCase("FN-006-02", "UTCID15", "B", Pre = "ACTIVE account", Input = "sign in with device platform of 51 characters (max 50)",
        Return = "No session", Exception = "IamException INVALID_DEVICE")]
    public async Task FN006_02_UTCID15_Login_DevicePlatformTooLong_Rejected()
    {
        _h.Accounts.Seed();
        Assert.Equal("INVALID_DEVICE", await Code(() => _h.Authentication().LoginAsync(
            Login(device: new LoginDevice { Identifier = "device-1", Platform = new string('p', 51) }), Ip)));
    }

    [Fact, UnitCase("FN-006-02", "UTCID16", "B", Pre = "ACTIVE account", Input = "sign in with device name of exactly 150 characters",
        Return = "TokenPair; device recorded with that name")]
    public async Task FN006_02_UTCID16_Login_DeviceNameAtLimit_Accepted()
    {
        _h.Accounts.Seed();
        Assert.IsType<TokenPair>(await _h.Authentication().LoginAsync(
            Login(device: new LoginDevice { Identifier = "device-1", Name = new string('n', 150) }), Ip));
        Assert.Equal(150, _h.Auth.Devices.Values.Single().DeviceName!.Length);
    }

    [Fact, UnitCase("FN-006-02", "UTCID17", "N", Pre = "My session S1 and another account's session S2", Input = "revoke S1",
        Return = "S1 revoked; S2 untouched")]
    public async Task FN006_02_UTCID17_RevokeSession_OtherAccountUntouched()
    {
        var me = _h.Accounts.Seed();
        var other = _h.Accounts.Seed("other@bizconnect.test");
        var s1 = _h.Auth.OpenSession(me.AccountId, FixedClock.T0);
        var s2 = _h.Auth.OpenSession(other.AccountId, FixedClock.T0);
        await _h.Authentication().RevokeSessionAsync(me.AccountId, s1.SessionId);
        Assert.NotNull(s1.RevokedAt);
        Assert.Null(s2.RevokedAt);
    }
}
