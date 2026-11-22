using BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailConfiguration;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Queries.GetEmailConfiguration;

public sealed class GetEmailConfigurationQueryHandlerTests
{


    [Fact]
    public async Task ShowsConfigurationWithoutTheSecret()
    {
        var store = new FakeEmailConfigurationStore { Current = TestData.Configuration() };

        var state = await new GetEmailConfigurationQueryHandler(store).Handle(new GetEmailConfigurationQuery(), default);

        Assert.True(state.Configured);
        Assert.True(state.Configuration!.CredentialConfigured);
    }
}
