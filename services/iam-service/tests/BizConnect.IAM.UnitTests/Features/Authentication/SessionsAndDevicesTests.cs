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

    [Fact, UnitCase("FN-006-01", "UTCID01", "N", Pre = "Signed in from one phone", Input = "list my devices", Return = "Pixel 8")]
    public async Task FN006_01_UTCID01_ListsDevices()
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

    [Fact, UnitCase("FN-006-02", "UTCID02", "A", Pre = "Session belongs to another account", Input = "revoke it", Return = "Not found", Exception = "IamException RESOURCE_NOT_FOUND")]
    public Task FN006_02_UTCID02_CannotRevokeForeignSession()
    {
        var me = _h.Accounts.Seed();
        var foreign = _h.Auth.OpenSession(_h.Accounts.Seed("other@bizconnect.test").AccountId, FixedClock.T0);
        return Expect.Failure(() => RevokeSession(me.AccountId, foreign.SessionId), "RESOURCE_NOT_FOUND");
    }

    private Task<IReadOnlyList<SessionView>> Sessions(Guid account, Guid current, int page, int size) =>
        new GetMySessionsQueryHandler(_h.Auth).Handle(new(account, current, page, size), default);

    [Fact, UnitCase("FN-006-02", "UTCID03", "B", Pre = "Device D1 already revoked yesterday", Input = "revoke D1 again", Return = "No error; nothing changes; no new event")]
    public async Task FN006_02_UTCID03_RevokingRevokedDeviceIsHarmless()
    {
        var account = _h.Accounts.Seed();
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = [1], FirstSeenAt = FixedClock.T0, RevokedAt = FixedClock.T0.AddDays(-1) };
        _h.Auth.Add(device);

        await RevokeDevice(account.AccountId, device.DeviceId);

        Assert.Equal(FixedClock.T0.AddDays(-1), device.RevokedAt);
        Assert.Empty(_h.Accounts.Events);
    }

}
