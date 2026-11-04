using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMyDevice;
using BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMySession;
using BizConnect.IAM.Application.Features.Authentication.Queries.GetMyDevices;
using BizConnect.IAM.Application.Features.Authentication.Queries.GetMySessions;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using static BizConnect.IAM.UnitTests.Common.AuthFlow;

namespace BizConnect.IAM.UnitTests.Features.Authentication;

public sealed class SessionsAndDevicesTests
{
    private readonly IamHarness _h = new();
    private static readonly LoginDevice Pixel = new() { Identifier = "device-1", Name = "Pixel 8", Platform = "Android" };

    private Task RevokeDevice(Guid account, Guid device) => new RevokeMyDeviceCommandHandler(_h.SessionActions()).Handle(new(account, device), default);
    private Task RevokeSession(Guid account, Guid session) => new RevokeMySessionCommandHandler(_h.SessionActions()).Handle(new(account, session), default);

    // FN-006-01 View sessions and devices
    [Fact, UnitCase("FN-006-01", "UTCID01", "N", Pre = "2 open sessions and 1 closed", Input = "list my sessions (current = S1)", Return = "2 sessions; S1 marked current")]
    public async Task FN006_01_UTCID01_ListsOpenSessions()
    {
        var account = _h.Accounts.Seed();
        var s1 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0).RevokedAt = FixedClock.T0;

        var list = await new GetMySessionsQueryHandler(_h.Auth).Handle(new(account.AccountId, s1.SessionId, 1, 20), default);

        Assert.Equal(2, list.Count);
        Assert.True(list.Single(s => s.SessionId == s1.SessionId).IsCurrent);
    }

    [Fact, UnitCase("FN-006-01", "UTCID02", "B", Pre = "Account with sessions", Input = "page size 101 (max 100)", Return = "No data", Exception = "IamException INVALID_PAGINATION")]
    public Task FN006_01_UTCID02_PageSizeOver100IsRejected() =>
        Expect.Failure(() => new GetMySessionsQueryHandler(_h.Auth).Handle(new(_h.Accounts.Seed().AccountId, Guid.NewGuid(), 1, 101), default), "INVALID_PAGINATION");

    [Fact, UnitCase("FN-006-01", "UTCID03", "N", Pre = "Signed in from one phone", Input = "list my devices", Return = "Pixel 8")]
    public async Task FN006_01_UTCID03_ListsDevices()
    {
        var account = _h.Accounts.Seed();
        await _h.Login(Credentials(device: Pixel));

        var devices = await new GetMyDevicesQueryHandler(_h.Auth).Handle(new(account.AccountId, 1, 20), default);

        Assert.Equal("Pixel 8", Assert.Single(devices).DeviceName);
    }

    // FN-006-02 Revoke session or device
    [Fact, UnitCase("FN-006-02", "UTCID01", "N", Pre = "Signed in on device D1", Input = "revoke D1", Return = "D1 revoked and its sessions closed", Log = "DeviceRevoked")]
    public async Task FN006_02_UTCID01_RevokeDeviceClosesItsSessions()
    {
        _h.Accounts.Seed();
        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials(device: Pixel)));
        var device = _h.Auth.Devices.Values.Single();

        await RevokeDevice(device.AccountId, device.DeviceId);

        Assert.Equal(FixedClock.T0, device.RevokedAt);
        Assert.NotNull(_h.Auth.Sessions[pair.SessionId].RevokedAt);
    }

    [Fact, UnitCase("FN-006-02", "UTCID02", "A", Pre = "Device D1 revoked", Input = "sign in again from D1", Return = "Refused", Exception = "IamException DEVICE_REVOKED")]
    public async Task FN006_02_UTCID02_RevokedDeviceCannotSignIn()
    {
        _h.Accounts.Seed();
        await _h.Login(Credentials(device: Pixel));
        var device = _h.Auth.Devices.Values.Single();
        await RevokeDevice(device.AccountId, device.DeviceId);

        await Expect.Failure(() => _h.Login(Credentials(device: Pixel)), "DEVICE_REVOKED");
    }

    [Fact, UnitCase("FN-006-02", "UTCID03", "N", Pre = "Session S2 on another browser", Input = "revoke S2", Return = "S2 closed")]
    public async Task FN006_02_UTCID03_RevokeSession()
    {
        var account = _h.Accounts.Seed();
        var s2 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);

        await RevokeSession(account.AccountId, s2.SessionId);

        Assert.Equal(FixedClock.T0, s2.RevokedAt);
    }

    [Fact, UnitCase("FN-006-02", "UTCID04", "A", Pre = "Session belongs to another account", Input = "revoke it", Return = "Not found", Exception = "IamException RESOURCE_NOT_FOUND")]
    public Task FN006_02_UTCID04_CannotRevokeForeignSession()
    {
        var me = _h.Accounts.Seed();
        var foreign = _h.Auth.OpenSession(_h.Accounts.Seed("other@bizconnect.test").AccountId, FixedClock.T0);
        return Expect.Failure(() => RevokeSession(me.AccountId, foreign.SessionId), "RESOURCE_NOT_FOUND");
    }

    [Fact, UnitCase("FN-006-02", "UTCID05", "A", Pre = "Session revoked by the user", Input = "refresh with its refresh token", Return = "Refused", Exception = "IamException INVALID_REFRESH_TOKEN")]
    public async Task FN006_02_UTCID05_RevokedSessionCannotRefresh()
    {
        var account = _h.Accounts.Seed();
        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials()));
        await RevokeSession(account.AccountId, pair.SessionId);

        await Expect.Failure(() => _h.Refresh(pair.RefreshToken), "INVALID_REFRESH_TOKEN");
    }

    private Task<IReadOnlyList<SessionView>> Sessions(Guid account, Guid current, int page, int size) =>
        new GetMySessionsQueryHandler(_h.Auth).Handle(new(account, current, page, size), default);

    [Fact, UnitCase("FN-006-01", "UTCID04", "B", Pre = "Account with sessions", Input = "page 0", Return = "No data", Exception = "IamException INVALID_PAGINATION")]
    public Task FN006_01_UTCID04_PageZeroIsRejected() => Expect.Failure(() => Sessions(_h.Accounts.Seed().AccountId, Guid.NewGuid(), 0, 20), "INVALID_PAGINATION");

    [Fact, UnitCase("FN-006-01", "UTCID05", "B", Pre = "Account with sessions", Input = "page size 0", Return = "No data", Exception = "IamException INVALID_PAGINATION")]
    public Task FN006_01_UTCID05_PageSizeZeroIsRejected() => Expect.Failure(() => Sessions(_h.Accounts.Seed().AccountId, Guid.NewGuid(), 1, 0), "INVALID_PAGINATION");

    [Fact, UnitCase("FN-006-01", "UTCID06", "B", Pre = "3 open sessions", Input = "page size 100 (the maximum)", Return = "All 3 sessions")]
    public async Task FN006_01_UTCID06_MaximumPageSizeIsAllowed()
    {
        var account = _h.Accounts.Seed();
        for (var i = 0; i < 3; i++) _h.Auth.OpenSession(account.AccountId, FixedClock.T0);

        Assert.Equal(3, (await Sessions(account.AccountId, Guid.NewGuid(), 1, 100)).Count);
    }

    [Fact, UnitCase("FN-006-01", "UTCID07", "N", Pre = "2 open sessions; current S1", Input = "page 2, size 1", Return = "1 session, not the current one")]
    public async Task FN006_01_UTCID07_SecondPage()
    {
        var account = _h.Accounts.Seed();
        var first = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0);

        Assert.False(Assert.Single(await Sessions(account.AccountId, first.SessionId, 2, 1)).IsCurrent);
    }

    [Fact, UnitCase("FN-006-01", "UTCID08", "A", Pre = "Another account has 2 sessions; mine has none", Input = "list my sessions", Return = "Empty list")]
    public async Task FN006_01_UTCID08_OtherAccountsSessionsAreHidden()
    {
        var me = _h.Accounts.Seed();
        var other = _h.Accounts.Seed("other@bizconnect.test");
        _h.Auth.OpenSession(other.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(other.AccountId, FixedClock.T0);

        Assert.Empty(await Sessions(me.AccountId, Guid.NewGuid(), 1, 20));
    }

    [Fact, UnitCase("FN-006-02", "UTCID06", "B", Pre = "Device D1 already revoked yesterday", Input = "revoke D1 again", Return = "No error; nothing changes; no new event")]
    public async Task FN006_02_UTCID06_RevokingRevokedDeviceIsHarmless()
    {
        var account = _h.Accounts.Seed();
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = [1], FirstSeenAt = FixedClock.T0, RevokedAt = FixedClock.T0.AddDays(-1) };
        _h.Auth.Add(device);

        await RevokeDevice(account.AccountId, device.DeviceId);

        Assert.Equal(FixedClock.T0.AddDays(-1), device.RevokedAt);
        Assert.Empty(_h.Accounts.Events);
    }

    [Fact, UnitCase("FN-006-02", "UTCID07", "N", Pre = "Session S1 on device D1 and S2 without a device", Input = "revoke D1", Return = "S1 closed; S2 still open")]
    public async Task FN006_02_UTCID07_RevokeDeviceKeepsOtherSessions()
    {
        var account = _h.Accounts.Seed();
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = [1], FirstSeenAt = FixedClock.T0 };
        _h.Auth.Add(device);
        var s1 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0, deviceId: device.DeviceId);
        var s2 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);

        await RevokeDevice(account.AccountId, device.DeviceId);

        Assert.NotNull(s1.RevokedAt);
        Assert.Null(s2.RevokedAt);
    }

    [Fact, UnitCase("FN-006-02", "UTCID08", "B", Pre = "Session already revoked", Input = "revoke it again", Return = "No error; no new event")]
    public async Task FN006_02_UTCID08_RevokingRevokedSessionIsHarmless()
    {
        var account = _h.Accounts.Seed();
        var session = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        session.RevokedAt = FixedClock.T0.AddMinutes(-5);

        await RevokeSession(account.AccountId, session.SessionId);

        Assert.Empty(_h.Accounts.Events);
    }

    [Fact, UnitCase("FN-006-02", "UTCID09", "B", Pre = "ACTIVE account", Input = "sign in with a device name of 151 characters (max 150)", Return = "No session", Exception = "IamException INVALID_DEVICE")]
    public Task FN006_02_UTCID09_DeviceNameOver150IsRejected()
    {
        _h.Accounts.Seed();
        return Expect.Failure(() => _h.Login(Credentials(device: new LoginDevice { Identifier = "device-1", Name = new string('n', 151) })), "INVALID_DEVICE");
    }

    [Fact, UnitCase("FN-006-02", "UTCID10", "B", Pre = "ACTIVE account", Input = "sign in with a device platform of 51 characters (max 50)", Return = "No session", Exception = "IamException INVALID_DEVICE")]
    public Task FN006_02_UTCID10_DevicePlatformOver50IsRejected()
    {
        _h.Accounts.Seed();
        return Expect.Failure(() => _h.Login(Credentials(device: new LoginDevice { Identifier = "device-1", Platform = new string('p', 51) })), "INVALID_DEVICE");
    }

    [Fact, UnitCase("FN-006-02", "UTCID11", "A", Pre = "Signed in on D1; D1 revoked afterwards", Input = "refresh the session token", Return = "No new tokens", Exception = "IamException INVALID_REFRESH_TOKEN")]
    public async Task FN006_02_UTCID11_RevokedDeviceCannotRefresh()
    {
        _h.Accounts.Seed();
        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials(device: Pixel)));
        var device = _h.Auth.Devices.Values.Single();
        await RevokeDevice(device.AccountId, device.DeviceId);

        await Expect.Failure(() => _h.Refresh(pair.RefreshToken), "INVALID_REFRESH_TOKEN");
    }

    [Fact, UnitCase("FN-006-02", "UTCID12", "A", Pre = "Account has no device with this id", Input = "revoke a random device id", Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public Task FN006_02_UTCID12_UnknownDevice() => Expect.Failure(() => RevokeDevice(_h.Accounts.Seed().AccountId, Guid.NewGuid()), "RESOURCE_NOT_FOUND");
}
