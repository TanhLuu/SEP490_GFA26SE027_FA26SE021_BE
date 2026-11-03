using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.MobilePush.Commands.RevokePushDevices;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands;

// FN-055-03 Enable/disable push and register/revoke Android device
public sealed class RevokePushDevicesTests
{
    private readonly FakePushDeviceStore _devices = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task Revoke(Guid? device) => new RevokePushDevicesCommandHandler(_devices).Handle(new RevokePushDevicesCommand(_me, device), default);

    [Fact, UnitCase("FN-055-03", "UTCID06", "N", Pre = "Account has a registered device", Input = "that device id", Return = "That device is revoked")]
    public async Task FN055_03_UTCID06_RevokesDevice()
    {
        var device = Guid.NewGuid();

        await Revoke(device);

        Assert.Equal((_me, (Guid?)device), Assert.Single(_devices.Revoked));
    }

    [Fact, UnitCase("FN-055-03", "UTCID07", "A", Pre = "None", Input = "device id = empty GUID", Return = "Nothing revoked",
        Exception = "AdminFault 400 INVALID_PUSH_DEVICE")]
    public async Task FN055_03_UTCID07_EmptyDeviceIdIsRejected()
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Revoke(Guid.Empty));

        Assert.Equal((400, "INVALID_PUSH_DEVICE"), (error.Status, error.Code));
        Assert.Empty(_devices.Revoked);
    }
}
