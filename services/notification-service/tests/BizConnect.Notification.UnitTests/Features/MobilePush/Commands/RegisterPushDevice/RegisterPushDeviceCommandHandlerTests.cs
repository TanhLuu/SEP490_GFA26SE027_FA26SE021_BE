using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.MobilePush.Commands.RegisterPushDevice;
using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands.RegisterPushDevice;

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

    [Fact]
    public Task PushDisabledRejectsRegistration()
    {
        _fcm.Enabled = false;
        return Rejected(Installation, 503, "MOBILE_PUSH_DISABLED");
    }

    [Fact]
    public Task TooShortInstallationIdIsRejected() => Rejected(new string('a', 19), 400, "INVALID_PUSH_DEVICE");

    [Fact]
    public async Task RegistersValidBoundaryLengthInstallationId()
    {
        var registration = await Register(new string('a', 20));
        Assert.Single(_devices.Registered);
        Assert.NotNull(registration);
    }
}
