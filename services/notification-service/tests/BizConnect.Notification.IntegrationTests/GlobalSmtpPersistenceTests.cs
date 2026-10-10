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
    public async Task Demo_provider_is_not_listed_cannot_be_saved_activated_verified_or_used_for_delivery()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync(); await Seed(fixture);
        var cipher = new CredentialCipher(new Keys());
        await using var db = fixture.Context();
        var demo = await db.NotificationProviders.SingleOrDefaultAsync(x => x.ProviderCode == "DEMO_SMTP") ?? new NotificationProvider { NotificationProviderId = Guid.NewGuid(), ProviderCode = "DEMO_SMTP",
            Name = "Obsolete demonstration", Channel = NotificationChannel.EMAIL, Status = CatalogStatus.ACTIVE };
        if (db.Entry(demo).State == EntityState.Detached) db.NotificationProviders.Add(demo);
        demo.Status = CatalogStatus.ACTIVE; await db.SaveChangesAsync();
        var providers = await Run(fixture, cipher, s => s.GetProviders(default));
        Assert.Equal("PLATFORM_SMTP", Assert.Single(providers).ProviderCode);
        var current = await Run(fixture, cipher, s => s.GetConfiguration(default));
        var request = new SaveEmailConfiguration(demo.NotificationProviderId, current.Configuration?.Version, "smtp.example.test", 25,
            SmtpSecurityMode.NONE, EmailAuthType.NONE, null, null, "sender@example.test", "Sender", null);
        var error = await Assert.ThrowsAsync<AdminFault>(() => Run(fixture, cipher, s => s.SaveConfiguration(request, Actor, default)));
        Assert.Equal(400, error.Status); Assert.Equal("EMAIL_PROVIDER_INVALID", error.Code);
        var saved = await Run(fixture, cipher, s => s.SaveConfiguration(request with { NotificationProviderId = null }, Actor, default));
        // Simulate an existing legacy ACTIVE demo config: even this persisted state cannot reach the SMTP transport.
        var config = await db.EmailConfigurations.SingleAsync(x => x.EmailConfigurationId == saved.EmailConfigurationId);
        config.NotificationProviderId = demo.NotificationProviderId; config.Status = CatalogStatus.ACTIVE; config.IsDefault = true;
        await db.SaveChangesAsync();
        error = await Assert.ThrowsAsync<AdminFault>(() => Run(fixture, cipher, s => s.SetConfigurationActive(new(config.Version), Actor, true, default)));
        Assert.Equal("EMAIL_PROVIDER_INVALID", error.Code);
        var validation = await Run(fixture, cipher, s => s.ValidateConfiguration(default)); Assert.False(validation.ConnectionVerified);
        Assert.Contains("EMAIL_PROVIDER_INVALID", validation.Errors);
        error = await Assert.ThrowsAsync<AdminFault>(() => new PostgresEmailDeliveryStore(db, TimeProvider.System).GetActiveConfigurationAsync(default));
        Assert.Equal("EMAIL_PROVIDER_INACTIVE", error.Code);
        // Operators can deactivate the old row and recover it through the single global Save API.
        await Run(fixture, cipher, s => s.SetConfigurationActive(new(config.Version), Actor, false, default));
    }
}
