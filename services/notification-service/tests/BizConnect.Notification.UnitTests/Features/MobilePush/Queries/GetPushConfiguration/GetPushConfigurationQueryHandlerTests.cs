using BizConnect.Notification.Application.Features.MobilePush.Queries.GetPushConfiguration;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Queries.GetPushConfiguration;

public sealed class GetPushConfigurationQueryHandlerTests
{


    [Fact]
    public async Task ReportsWhetherPushIsEnabled()
    {
        var fcm = new FakeFcmConfiguration { Enabled = false };

        Assert.False(await new GetPushConfigurationQueryHandler(fcm).Handle(new GetPushConfigurationQuery(), default));
    }
}
