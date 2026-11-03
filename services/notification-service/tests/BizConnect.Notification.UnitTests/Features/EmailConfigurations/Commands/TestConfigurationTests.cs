using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.TestConfiguration;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Commands;

// FN-056-02 Send test email
public sealed class TestConfigurationTests
{
    private readonly FakeEmailConfigurationStore _store = new() { Current = TestData.Configuration() };
    private readonly FakeEmailTransport _transport = new();

    private Task<ValidationView> Test() => new TestConfigurationCommandHandler(_store, _transport).Handle(new TestConfigurationCommand(), default);

    [Fact, UnitCase("FN-056-02", "UTCID01", "N", Pre = "Complete configuration; SMTP server accepts the login", Input = "test",
        Return = "Valid and verified, status SMTP_VERIFIED")]
    public async Task FN056_02_UTCID01_VerifiesWorkingConfiguration()
    {
        var result = await Test();

        Assert.Equal((true, true, "SMTP_VERIFIED"), (result.ConfigurationValid, result.ConnectionVerified, result.Status));
    }

    [Fact, UnitCase("FN-056-02", "UTCID02", "A", Pre = "No configuration saved", Input = "test",
        Return = "CONFIGURATION_INVALID with EMAIL_CONFIGURATION_NOT_FOUND; SMTP not contacted")]
    public async Task FN056_02_UTCID02_MissingConfigurationIsReportedWithoutConnecting()
    {
        _store.Current = null;

        var result = await Test();

        Assert.Equal(("CONFIGURATION_INVALID", "EMAIL_CONFIGURATION_NOT_FOUND"), (result.Status, Assert.Single(result.Errors)));
        Assert.Equal(0, _transport.Verifications);
    }

    [Fact, UnitCase("FN-056-02", "UTCID03", "A", Pre = "SMTP server rejects the login", Input = "test",
        Return = "Valid but not verified, SMTP_AUTHENTICATION_FAILED")]
    public async Task FN056_02_UTCID03_RejectedLoginIsReported()
    {
        _transport.Result = TransportCategory.AuthenticationFailed;

        var result = await Test();

        Assert.Equal((false, "SMTP_AUTHENTICATION_FAILED"), (result.ConnectionVerified, result.Status));
    }
}
