using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SetConfigurationActive;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Commands.SetConfigurationActive;

public sealed class SetConfigurationActiveCommandHandlerTests
{
    private readonly FakeEmailConfigurationStore _store = new();

    private Task<EmailConfigurationView> Activate() => new SetConfigurationActiveCommandHandler(_store, new TestClock(TestData.T0.AddDays(1)))
        .Handle(new SetConfigurationActiveCommand(new ConfigurationVersion(1), Guid.NewGuid(), true), default);

    [Fact]
    public async Task ActivatesCompleteConfiguration()
    {
        _store.Current = TestData.Configuration(CatalogStatus.INACTIVE);

        var view = await Activate();

        Assert.Equal((CatalogStatus.ACTIVE, true), (view.Status, view.IsDefault));
    }

    [Fact]
    public async Task IncompleteConfigurationCannotBeActivated()
    {
        var current = _store.Current = TestData.Configuration(CatalogStatus.INACTIVE);
        (current.CredentialCiphertext, current.CredentialKeyVersion) = (null, null);

        var error = await Assert.ThrowsAsync<AdminFault>(Activate);

        Assert.Equal((400, "EMAIL_CONFIGURATION_INVALID"), (error.Status, error.Code));
        Assert.Equal(0, _store.Saves);
    }
}
