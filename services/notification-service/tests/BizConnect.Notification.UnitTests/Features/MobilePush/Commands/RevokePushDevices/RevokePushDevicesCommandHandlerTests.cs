using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.MobilePush.Commands.RevokePushDevices;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands.RevokePushDevices;

/// <summary>Revokes push devices for valid account and device identifiers while rejecting empty GUIDs.</summary>
[Trait("Scope", "Core")]
public sealed class RevokePushDevicesCommandHandlerTests
{
    private readonly FakePushDeviceStore _devices = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task Revoke(Guid? device, Guid? account = null) =>
        new RevokePushDevicesCommandHandler(_devices).Handle(new RevokePushDevicesCommand(account ?? _me, device), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RevokesDevice()
    {
        // Arrange
        var device = Guid.NewGuid();

        // Act
        await Revoke(device);

        // Assert
        Assert.Equal((_me, (Guid?)device), Assert.Single(_devices.Revoked));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EmptyDeviceIdIsRejectedWithoutRevoking()
    {
        // Arrange & Act
        var error = await Assert.ThrowsAsync<AdminFault>(() => Revoke(Guid.Empty));

        // Assert: empty device GUID must fail validation and never touch the store.
        Assert.Equal((400, "INVALID_PUSH_DEVICE"), (error.Status, error.Code));
        Assert.Empty(_devices.Revoked);
    }
}
