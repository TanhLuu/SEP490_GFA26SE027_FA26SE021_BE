using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SetConfigurationActive;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Commands;

// FN-056-01 View, save and activate/deactivate email configuration
public sealed class SetConfigurationActiveTests
{
    private readonly FakeEmailConfigurationStore _store = new();

    private Task<EmailConfigurationView> Activate() => new SetConfigurationActiveCommandHandler(_store, new TestClock(TestData.T0.AddDays(1)))
        .Handle(new SetConfigurationActiveCommand(new ConfigurationVersion(1), Guid.NewGuid(), true), default);

    [Fact, UnitCase("FN-056-01", "UTCID04", "N", Pre = "Complete inactive configuration, version 1", Input = "activate, version 1",
        Return = "Active default sender")]
    public async Task FN056_01_UTCID04_ActivatesCompleteConfiguration()
    {
        _store.Current = TestData.Configuration(CatalogStatus.INACTIVE);

        var view = await Activate();

        Assert.Equal((CatalogStatus.ACTIVE, true), (view.Status, view.IsDefault));
    }

    [Fact, UnitCase("FN-056-01", "UTCID10", "A", Pre = "Configuration uses an app password but none is stored", Input = "activate",
        Return = "Rejected, nothing saved", Exception = "AdminFault 400 EMAIL_CONFIGURATION_INVALID")]
    public async Task FN056_01_UTCID10_IncompleteConfigurationCannotBeActivated()
    {
        var current = _store.Current = TestData.Configuration(CatalogStatus.INACTIVE);
        (current.CredentialCiphertext, current.CredentialKeyVersion) = (null, null);

        var error = await Assert.ThrowsAsync<AdminFault>(Activate);

        Assert.Equal((400, "EMAIL_CONFIGURATION_INVALID"), (error.Status, error.Code));
        Assert.Equal(0, _store.Saves);
    }
}
