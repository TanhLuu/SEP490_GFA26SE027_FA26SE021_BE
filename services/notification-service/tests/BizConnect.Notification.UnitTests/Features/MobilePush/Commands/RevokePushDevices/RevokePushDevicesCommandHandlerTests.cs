using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.MobilePush.Commands.RevokePushDevices;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands.RevokePushDevices;

public sealed class RevokePushDevicesCommandHandlerTests
{
    private readonly FakePushDeviceStore _devices = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task Revoke(Guid? device) => new RevokePushDevicesCommandHandler(_devices).Handle(new RevokePushDevicesCommand(_me, device), default);

    [Fact]
    public async Task RevokesDevice()
    {
        var device = Guid.NewGuid();

        await Revoke(device);

        Assert.Equal((_me, (Guid?)device), Assert.Single(_devices.Revoked));
    }
}
