using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Application.Features.MobilePush.Commands.RegisterPushDevice;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands;

// FN-055-03 Enable/disable push and register/revoke Android devices
public sealed class RegisterPushDeviceTests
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

    [Fact, UnitCase("FN-055-03", "UTCID04", "A", Pre = "Push turned off on the server", Input = "valid installation id",
        Return = "Nothing registered", Exception = "AdminFault 503 MOBILE_PUSH_DISABLED")]
    public Task FN055_03_UTCID04_PushDisabledRejectsRegistration()
    {
        _fcm.Enabled = false;
        return Rejected(Installation, 503, "MOBILE_PUSH_DISABLED");
    }

    [Fact, UnitCase("FN-055-03", "UTCID06", "B", Pre = "Push enabled", Input = "installation id of 19 characters (minimum 20)", Return = "Rejected",
        Exception = "AdminFault 400 INVALID_PUSH_DEVICE")]
    public Task FN055_03_UTCID06_TooShortInstallationIdIsRejected() => Rejected(new string('a', 19), 400, "INVALID_PUSH_DEVICE");

}
