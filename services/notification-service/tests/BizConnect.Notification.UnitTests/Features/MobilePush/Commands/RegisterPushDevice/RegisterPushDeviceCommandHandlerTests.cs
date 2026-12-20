using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Application.Features.MobilePush.Commands.RegisterPushDevice;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands.RegisterPushDevice;

/// <summary>Validates mobile push availability and installation ID boundaries before registering a device.</summary>
[Trait("Scope", "Core")]
public sealed class RegisterPushDeviceCommandHandlerTests
{
    private const string Installation = "android-install_01:abcdefghij.k";
    private readonly FakeFcmConfiguration _fcm = new();
    private readonly FakePushDeviceStore _devices = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task<PushDeviceRegistration> Register(string installation = Installation) =>
        new RegisterPushDeviceCommandHandler(_devices, _fcm).Handle(new RegisterPushDeviceCommand(_me, new RegisterPushDeviceRequest(installation)), default);

    private async Task Rejected(string installation, int status, string code)
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Register(installation));
        Assert.Equal((status, code), (error.Status, error.Code));
        Assert.Empty(_devices.Registered);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task PushDisabledRejectsRegistration()
    {
        // Arrange
        _fcm.Enabled = false;

        // Act & Assert
        return Rejected(Installation, 503, "MOBILE_PUSH_DISABLED");
    }

    [Trait("Type", "A")]
    [Fact]
    public Task TooShortInstallationIdIsRejected() =>
        // Arrange, Act & Assert: 19 chars is below the 20-char minimum boundary.
        Rejected(new string('a', 19), 400, "INVALID_PUSH_DEVICE");

    [Trait("Type", "B")]
    [Fact]
    public async Task RegistersValidBoundaryLengthInstallationId()
    {
        // Arrange & Act: 20 chars meets the minimum boundary.
        var registration = await Register(new string('a', 20));

        // Assert
        Assert.Single(_devices.Registered);
        Assert.NotNull(registration);
    }
}
