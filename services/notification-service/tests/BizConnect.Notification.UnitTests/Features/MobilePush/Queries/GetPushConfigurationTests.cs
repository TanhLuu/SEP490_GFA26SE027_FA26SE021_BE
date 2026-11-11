using BizConnect.Notification.Application.Features.MobilePush.Queries.GetPushConfiguration;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Queries;

// FN-055-03 Enable/disable push and register/revoke Android devices
public sealed class GetPushConfigurationTests
{
    [Fact, UnitCase("FN-055-03", "UTCID01", "N", Pre = "Server has Firebase push turned off", Input = "None", Return = "false")]
    public async Task FN055_03_UTCID01_ReportsWhetherPushIsEnabled()
    {
        var fcm = new FakeFcmConfiguration { Enabled = false };

        Assert.False(await new GetPushConfigurationQueryHandler(fcm).Handle(new GetPushConfigurationQuery(), default));
    }
}
