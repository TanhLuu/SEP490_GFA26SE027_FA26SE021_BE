using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.EmailDelivery;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static BizConnect.Notification.IntegrationTests.AdministrationTestSupport;

namespace BizConnect.Notification.IntegrationTests;

public sealed class GlobalSmtpPersistenceTests
{
    [Fact]
    public async Task Global_configuration_defaults_provider_keeps_blank_credentials_and_changes_one_active_row()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync(); await Seed(fixture);
        var cipher = new CredentialCipher(new Keys());
        var initial = await Run(fixture, cipher, s => s.GetConfiguration(default));
        var request = new SaveEmailConfiguration(null, initial.Configuration?.Version, "smtp.gmail.com", 587,
            SmtpSecurityMode.STARTTLS, EmailAuthType.USER_PASSWORD, "mailer@example.test", "controlled-app-password",
            "mailer@example.test", "BizConnect", "reply@example.test");
        var saved = await Run(fixture, cipher, s => s.SaveConfiguration(request, Actor, default));
        Assert.Equal(GlobalSmtp.ProviderId, saved.NotificationProviderId); Assert.Equal("PLATFORM_SMTP", saved.ProviderCode);
        await using var inspect = fixture.Context();
        var original = (await inspect.EmailConfigurations.AsNoTracking().SingleAsync(x => x.EmailConfigurationId == saved.EmailConfigurationId)).CredentialCiphertext!;
        foreach (var blank in new string?[] { null, "" })
        {
            saved = await Run(fixture, cipher, s => s.SaveConfiguration(request with { Version = saved.Version, Credential = blank }, Actor, default));
            Assert.Equal(original, (await inspect.EmailConfigurations.AsNoTracking().SingleAsync(x => x.EmailConfigurationId == saved.EmailConfigurationId)).CredentialCiphertext);
        }
        saved = await Run(fixture, cipher, s => s.SaveConfiguration(request with { Version = saved.Version, Credential = "replacement-app-password" }, Actor, default));
        var row = await inspect.EmailConfigurations.AsNoTracking().SingleAsync(x => x.EmailConfigurationId == saved.EmailConfigurationId);
        Assert.NotEqual(original, row.CredentialCiphertext);
        Assert.Equal("replacement-app-password", cipher.Unprotect(row.CredentialCiphertext!, row.CredentialKeyVersion!, row.EmailConfigurationId));
        var active = await Run(fixture, cipher, s => s.SetConfigurationActive(new(saved.Version), Actor, true, default));
        var connection = await new PostgresEmailDeliveryStore(inspect, TimeProvider.System).GetActiveConfigurationAsync(default);
        Assert.Equal(saved.EmailConfigurationId, connection.ConfigurationId); Assert.Equal(GlobalSmtp.ProviderId, connection.ProviderId);
        var edited = await Run(fixture, cipher, s => s.SaveConfiguration(request with { Version = active.Version, Credential = "", FromDisplayName = "Updated sender" }, Actor, default));
        Assert.Equal(saved.EmailConfigurationId, edited.EmailConfigurationId);
        Assert.Single(await inspect.EmailConfigurations.Where(x => x.Status == CatalogStatus.ACTIVE).ToArrayAsync());
        var validation = await Run(fixture, cipher, s => s.ValidateConfiguration(default)); Assert.True(validation.ConnectionVerified);
        var json = System.Text.Json.JsonSerializer.Serialize(edited);
        Assert.DoesNotContain("replacement-app-password", json); Assert.DoesNotContain("CredentialCiphertext", json);
        await Run(fixture, cipher, s => s.SetConfigurationActive(new(edited.Version), Actor, false, default));
        Assert.Empty(await inspect.EmailConfigurations.Where(x => x.Status == CatalogStatus.ACTIVE).ToArrayAsync());
    }

    [Fact]
    public async Task Only_the_platform_smtp_provider_is_accepted()
    {
        // The platform SMTP sender is the only provider; any other id in the request is refused.
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync(); await Seed(fixture);
        var cipher = new CredentialCipher(new Keys());
        var current = await Run(fixture, cipher, s => s.GetConfiguration(default));
        var request = new SaveEmailConfiguration(Guid.NewGuid(), current.Configuration?.Version, "smtp.example.test", 25,
            SmtpSecurityMode.NONE, EmailAuthType.NONE, null, null, "sender@example.test", "Sender", null);
        var error = await Assert.ThrowsAsync<AdminFault>(() => Run(fixture, cipher, s => s.SaveConfiguration(request, Actor, default)));
        Assert.Equal(400, error.Status); Assert.Equal("EMAIL_PROVIDER_INVALID", error.Code);
        var saved = await Run(fixture, cipher, s => s.SaveConfiguration(request with { NotificationProviderId = null }, Actor, default));
        Assert.Equal((GlobalSmtp.ProviderId, GlobalSmtp.ProviderCode), (saved.NotificationProviderId, saved.ProviderCode));
        // Until the configuration is activated, nothing reaches the SMTP transport.
        await using var db = fixture.Context();
        error = await Assert.ThrowsAsync<AdminFault>(() => new PostgresEmailDeliveryStore(db, TimeProvider.System).GetActiveConfigurationAsync(default));
        Assert.Equal("EMAIL_CONFIGURATION_NOT_ACTIVE", error.Code);
    }
}
