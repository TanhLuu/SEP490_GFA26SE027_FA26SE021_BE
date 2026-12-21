using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SaveConfiguration;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations.Commands.SaveConfiguration;

/// <summary>Preserves stored secrets on empty replacement, enforces optimistic concurrency, and rejects invalid SMTP settings.</summary>
[Trait("Scope", "Core")]
public sealed class SaveConfigurationCommandHandlerTests
{
    private readonly FakeEmailConfigurationStore _store = new();
    private readonly FakeCredentialCipher _cipher = new();
    private readonly Guid _admin = Guid.NewGuid();

    private Task<EmailConfigurationView> Save(SaveEmailConfiguration request) =>
        new SaveConfigurationCommandHandler(_store, _cipher, new TestClock(TestData.T0.AddDays(1))).Handle(new SaveConfigurationCommand(request, _admin), default);

    private async Task Rejected(SaveEmailConfiguration request, int status, string code)
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Save(request));
        Assert.Equal((status, code), (error.Status, error.Code));
        Assert.Equal(0, _store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task FirstSaveCreatesInactiveConfiguration()
    {
        // Arrange
        var request = TestData.SaveRequest();

        // Act
        var view = await Save(request);

        // Assert: first save stays inactive until explicitly activated and encrypts the credential.
        Assert.Equal((CatalogStatus.INACTIVE, true, true), (view.Status, view.IsDefault, view.CredentialConfigured));
        Assert.Equal(["app-password-123"], _cipher.Protected);
        Assert.DoesNotContain("app-password-123", System.Text.Json.JsonSerializer.Serialize(view));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task EmptyPasswordKeepsTheStoredOne()
    {
        // Arrange
        var stored = (_store.Current = TestData.Configuration()).CredentialCiphertext;

        // Act
        var view = await Save(TestData.SaveRequest(version: 1, credential: null) with { SmtpHost = "mail.bizconnect.vn" });

        // Assert: omitting the replacement credential preserves the existing ciphertext.
        Assert.Equal("mail.bizconnect.vn", view.SmtpHost);
        Assert.Same(stored, _store.Current.CredentialCiphertext);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task StaleVersionIsAConflict()
    {
        // Arrange
        _store.Current = TestData.Configuration();
        _store.Current.Version = 3;

        // Act & Assert: stale version must not overwrite configuration.
        return Rejected(TestData.SaveRequest(version: 2), 409, "CONCURRENCY_CONFLICT");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task InvalidSmtpSettingsAreRejectedWithoutSavingOrEncrypting()
    {
        // Arrange
        var invalid = TestData.SaveRequest() with { SmtpPort = 0 };

        // Act & Assert: invalid port fails before credential encryption or persistence.
        await Rejected(invalid, 400, "EMAIL_CONFIGURATION_INVALID");
        Assert.Empty(_cipher.Protected);
    }
}
