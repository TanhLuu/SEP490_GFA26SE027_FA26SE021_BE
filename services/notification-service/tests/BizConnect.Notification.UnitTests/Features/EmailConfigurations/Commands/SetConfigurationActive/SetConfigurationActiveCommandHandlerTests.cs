using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SetConfigurationActive;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Commands.SetConfigurationActive;

/// <summary>Activates only complete SMTP configurations and rejects stale versions without saving.</summary>
[Trait("Scope", "Core")]
public sealed class SetConfigurationActiveCommandHandlerTests
{
    private readonly FakeEmailConfigurationStore _store = new();

    private Task<EmailConfigurationView> Activate(long version = 1, bool active = true) =>
        new SetConfigurationActiveCommandHandler(_store, new TestClock(TestData.T0.AddDays(1)))
            .Handle(new SetConfigurationActiveCommand(new ConfigurationVersion(version), Guid.NewGuid(), active), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ActivatesCompleteConfiguration()
    {
        // Arrange
        _store.Current = TestData.Configuration(CatalogStatus.INACTIVE);

        // Act
        var view = await Activate();

        // Assert
        Assert.Equal((CatalogStatus.ACTIVE, true), (view.Status, view.IsDefault));
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionIsRejectedWithoutSaving()
    {
        // Arrange
        _store.Current = TestData.Configuration(CatalogStatus.INACTIVE);
        _store.Current.Version = 2;

        // Act
        var error = await Assert.ThrowsAsync<AdminFault>(() => Activate(version: 1));

        // Assert: concurrency conflict leaves configuration unchanged.
        Assert.Equal((409, "CONCURRENCY_CONFLICT"), (error.Status, error.Code));
        Assert.Equal(0, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task IncompleteCredentialCannotBeActivated()
    {
        // Arrange
        var config = TestData.Configuration(CatalogStatus.INACTIVE);
        config.CredentialCiphertext = null;
        _store.Current = config;

        // Act
        var error = await Assert.ThrowsAsync<AdminFault>(() => Activate());

        // Assert: activation requires a stored credential when auth is enabled.
        Assert.Equal((400, "EMAIL_CONFIGURATION_INVALID"), (error.Status, error.Code));
        Assert.Equal(0, _store.Saves);
    }
}
