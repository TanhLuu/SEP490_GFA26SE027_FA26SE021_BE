using BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMyDevice;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.UnitTests.Common;
using Xunit;
using static BizConnect.IAM.UnitTests.Common.AuthFlow;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands.RevokeMyDevice;

/// <summary>
/// Revoking a device also closes its sessions. A repeated revocation is harmless.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RevokeMyDeviceCommandHandlerTests
{
    private readonly IamHarness _h = new();
    private static readonly LoginDevice Pixel = new() { Identifier = "device-1", Name = "Pixel 8", Platform = "Android" };

    private Task RevokeDevice(Guid account, Guid device) => new RevokeMyDeviceCommandHandler(_h.SessionActions()).Handle(new(account, device), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RevokeDeviceClosesItsSessions()
    {
        _h.Accounts.Seed();
        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials(device: Pixel)));
        var device = _h.Auth.Devices.Values.Single();

        await RevokeDevice(device.AccountId, device.DeviceId);

        Assert.Equal(FixedClock.T0, device.RevokedAt);
        Assert.NotNull(_h.Auth.Sessions[pair.SessionId].RevokedAt);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RevokingRevokedDeviceIsHarmless()
    {
        var account = _h.Accounts.Seed();
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = [1], FirstSeenAt = FixedClock.T0, RevokedAt = FixedClock.T0.AddDays(-1) };
        _h.Auth.Add(device);

        await RevokeDevice(account.AccountId, device.DeviceId);

        Assert.Equal(FixedClock.T0.AddDays(-1), device.RevokedAt);
        Assert.Empty(_h.Accounts.Events);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task UnknownDeviceIsNotFound()
    {
        var account = _h.Accounts.Seed();
        return Expect.Failure(() => RevokeDevice(account.AccountId, Guid.NewGuid()), "RESOURCE_NOT_FOUND");
    }
}
