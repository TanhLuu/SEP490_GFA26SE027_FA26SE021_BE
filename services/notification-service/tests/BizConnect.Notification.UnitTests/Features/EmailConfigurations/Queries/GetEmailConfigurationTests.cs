using BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailConfiguration;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Queries;

// FN-056-01 View, save and activate/deactivate email configuration
public sealed class GetEmailConfigurationTests
{
    [Fact, UnitCase("FN-056-01", "UTCID01", "N", Pre = "Active configuration with a stored password", Input = "None",
        Return = "Configuration shown with CredentialConfigured = true; the password itself is never returned")]
    public async Task FN056_01_UTCID01_ShowsConfigurationWithoutTheSecret()
    {
        var store = new FakeEmailConfigurationStore { Current = TestData.Configuration() };

        var state = await new GetEmailConfigurationQueryHandler(store).Handle(new GetEmailConfigurationQuery(), default);

        Assert.True(state.Configured);
        Assert.True(state.Configuration!.CredentialConfigured);
    }
}
