using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.TestConfiguration;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Commands.TestConfiguration;

public sealed class TestConfigurationCommandHandlerTests
{
    private readonly FakeEmailConfigurationStore _store = new() { Current = TestData.Configuration() };
    private readonly FakeEmailTransport _transport = new();

    private Task<ValidationView> Test() => new TestConfigurationCommandHandler(_store, _transport).Handle(new TestConfigurationCommand(), default);

    [Fact]
    public async Task VerifiesWorkingConfiguration()
    {
        var result = await Test();

        Assert.Equal((true, true, "SMTP_VERIFIED"), (result.ConfigurationValid, result.ConnectionVerified, result.Status));
    }

    [Fact]
    public async Task MissingConfigurationIsReportedWithoutConnecting()
    {
        _store.Current = null;

        var result = await Test();

        Assert.Equal(("CONFIGURATION_INVALID", "EMAIL_CONFIGURATION_NOT_FOUND"), (result.Status, Assert.Single(result.Errors)));
        Assert.Equal(0, _transport.Verifications);
    }
}
