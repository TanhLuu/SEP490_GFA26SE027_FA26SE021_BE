using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.MobilePush.Commands.RevokePushDevices;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands;

// FN-055-03 Enable/disable push and register/revoke Android devices
public sealed class RevokePushDevicesTests
{
    private readonly FakePushDeviceStore _devices = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task Revoke(Guid? device) => new RevokePushDevicesCommandHandler(_devices).Handle(new RevokePushDevicesCommand(_me, device), default);

    [Fact, UnitCase("FN-055-03", "UTCID02", "N", Pre = "Account has a registered device", Input = "that device id", Return = "That device is revoked")]
    public async Task FN055_03_UTCID02_RevokesDevice()
    {
        var device = Guid.NewGuid();

        await Revoke(device);

        Assert.Equal((_me, (Guid?)device), Assert.Single(_devices.Revoked));
    }

}
