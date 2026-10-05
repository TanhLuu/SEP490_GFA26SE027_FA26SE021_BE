using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.API.Controllers;
using BizConnect.Notification.Infrastructure.Administration;
using BizConnect.Notification.Infrastructure.EmailDelivery;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static BizConnect.Notification.IntegrationTests.AdministrationTestSupport;

namespace BizConnect.Notification.IntegrationTests;

public sealed class SmtpVerificationApiTests
{
    [Fact, Trait("Suite", "API")]
    public async Task Production_transport_fails_safely_for_key_errors_redacts_logs_survives_host_restart_and_limits_admin_connection_tests()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync();
        var master = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var settings = new Dictionary<string, string?> { ["CredentialEncryption:CurrentKeyVersion"] = "test",
            ["CredentialEncryption:Keys:test"] = master, ["InternalEmail:Credentials:current"] = "SERVICE-CREDENTIAL-" + Guid.NewGuid().ToString("N") };
        var keys = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var cipher = new CredentialCipher(new ExternalCredentialKeys(keys));
        var smtpCredential = "SMTP-CREDENTIAL-" + Guid.NewGuid().ToString("N");
        var prepared = await EmailDeliveryPersistenceTests.Prepare(fixture, cipher, smtpCredential);
        var sessions = new ControlledSmtpSessions(); var logs = new CapturedLogs();
        WebApplicationFactory<Program> RestartHost() => Host(fixture, transport: new MailKitEmailTransport(
            new CredentialCipher(new ExternalCredentialKeys(keys)), sessions)).WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
            builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(logs));
        });
        await using (var host = RestartHost())
        {
            using var client = host.CreateClient(); client.DefaultRequestHeaders.Add("X-Test-Actor", "SUPER_ADMIN");
            async Task<string> Verify()
            {
                using var response = await client.PostAsync("/api/admin/email-configuration/test", null);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                return (await response.Content.ReadFromJsonAsync<ValidationView>(Json))!.Status;
            }
            Assert.Equal("SMTP_VERIFIED", await Verify());
            await using var db = fixture.Context(); var encrypted = (await db.EmailConfigurations.AsNoTracking().SingleAsync()).CredentialCiphertext!;
            keys["CredentialEncryption:Keys:test"] = null;
            Assert.Equal("CREDENTIAL_ENCRYPTION_UNAVAILABLE", await Verify());
            keys["CredentialEncryption:Keys:test"] = master;
            await fixture.SqlAsync("UPDATE email_configuration SET credential_key_version='missing'", Array.Empty<object>());
            Assert.Equal("CREDENTIAL_ENCRYPTION_UNAVAILABLE", await Verify());
            await fixture.SqlAsync("UPDATE email_configuration SET credential_key_version='test'", Array.Empty<object>());
            keys["CredentialEncryption:Keys:test"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            Assert.Equal("SMTP_CREDENTIAL_INVALID", await Verify());
            keys["CredentialEncryption:Keys:test"] = master;
            var tampered = encrypted.ToArray(); tampered[^1] ^= 1;
            await fixture.SqlAsync("UPDATE email_configuration SET credential_ciphertext=$1", tampered);
            Assert.Equal("SMTP_CREDENTIAL_INVALID", await Verify());
            await fixture.SqlAsync("UPDATE email_configuration SET credential_ciphertext=$1", encrypted);
            Assert.Equal("SMTP_VERIFIED", await Verify());
            Assert.All(sessions.Created, session => Assert.Null(session.Message));
            Assert.All(sessions.Created, session => Assert.True(session.Disposed));
            foreach (var route in new[] { "/health/live", "/health/ready" }) Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(route)).StatusCode);
        }
        // A fresh API host runs the normal create-missing seed again against the same persisted edited data/key.
        await using (var host = RestartHost())
        {
            using var client = host.CreateClient(); client.DefaultRequestHeaders.Add("X-Test-Actor", "SUPER_ADMIN");
            var current = (await client.GetFromJsonAsync<ConfigurationState>("/api/admin/email-configuration", Json))!.Configuration!;
            Assert.Equal(prepared.Configuration.Version, current.Version); Assert.Equal("Persisted sender", current.FromDisplayName);
            var template = await client.GetFromJsonAsync<TemplateView>($"/api/admin/email-templates/{prepared.TemplateId}", Json);
            Assert.Equal(prepared.VersionId, Assert.Single(template!.Versions, version => version.IsActive).TemplateVersionId);
            for (var i = 0; i < EmailConfigurationTestRateLimit.PermitLimit; i++)
            {
                using var response = await client.PostAsync("/api/admin/email-configuration/test", null);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.True((await response.Content.ReadFromJsonAsync<ValidationView>(Json))!.ConnectionVerified);
            }
            var count = sessions.Created.Count;
            using var rejected = await client.PostAsync("/api/admin/email-configuration/test", null);
            Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode); Assert.Equal(count, sessions.Created.Count);
            Assert.Contains("RATE_LIMITED", await rejected.Content.ReadAsStringAsync()); Assert.True(rejected.Headers.Contains("Retry-After"));
            // Same running API and persisted config, independent verified account, independent bucket.
            client.DefaultRequestHeaders.Add("X-Test-Account", Guid.NewGuid().ToString());
            using var independent = await client.PostAsync("/api/admin/email-configuration/test", null);
            Assert.Equal(HttpStatusCode.OK, independent.StatusCode);
            Assert.True((await independent.Content.ReadFromJsonAsync<ValidationView>(Json))!.ConnectionVerified);
            Assert.Equal(count + 1, sessions.Created.Count);
            client.DefaultRequestHeaders.Remove("X-Test-Account");
            using var stillLimited = await client.PostAsync("/api/admin/email-configuration/test", null);
            Assert.Equal(HttpStatusCode.TooManyRequests, stillLimited.StatusCode); Assert.Equal(count + 1, sessions.Created.Count);
            // Exercise the real SMTP adapter behind HTTP with deliberately reflective provider exceptions and all secret markers.
            var raw = "RAW-TOKEN-" + Guid.NewGuid().ToString("N"); var jwt = "JWT-" + Guid.NewGuid().ToString("N");
            var serviceCredential = settings["InternalEmail:Credentials:current"]!;
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwt);
            client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.KeyHeader, "current");
            client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.CredentialHeader, serviceCredential);
            var request = new InternalEmailDelivery { RequestId = Guid.NewGuid(), TemplateCode = "EMAIL_VERIFICATION", Locale = "vi-VN",
                RecipientAccountId = Guid.NewGuid(), RecipientEmail = "recipient@example.test", CorrelationId = Guid.NewGuid().ToString("N"),
                TemplateVariables = [new("displayName", "Recipient"), new("actionUrl", "https://app.example.test/action?token=" + raw), new("expiresAt", "2030-01-01T00:00:00Z")] };
            sessions.Failure = new Exception(string.Join(' ', raw, jwt, serviceCredential, smtpCredential));
            using var failed = await client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json);
            var safeResponse = await failed.Content.ReadAsStringAsync(); Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
            Assert.Equal("SMTP_PROVIDER_ERROR", (await failed.Content.ReadFromJsonAsync<EmailDeliveryResult>(Json))!.Code);
            sessions.Failure = null;
            var next = new InternalEmailDelivery { RequestId = Guid.NewGuid(), TemplateCode = request.TemplateCode, Locale = request.Locale,
                RecipientAccountId = request.RecipientAccountId, RecipientEmail = request.RecipientEmail,
                CorrelationId = request.CorrelationId, TemplateVariables = request.TemplateVariables };
            using var sent = await client.PostAsJsonAsync("/api/internal/email-deliveries", next, Json);
            Assert.True((await sent.Content.ReadFromJsonAsync<EmailDeliveryResult>(Json))!.Accepted);
            var message = sessions.Created.Last().Message!;
            Assert.True(sessions.Created.Last().AuthenticatedCredential == smtpCredential);
            foreach (var secret in new[] { raw, jwt, serviceCredential, smtpCredential, message.HtmlBody!, message.Subject! })
            {
                var logged = logs.Entries.Any(line => line.Contains(secret, StringComparison.Ordinal)); Assert.False(logged);
                Assert.False(safeResponse.Contains(secret, StringComparison.Ordinal));
            }
            await EmailDeliveryPersistenceTests.AssertNotInDatabase(fixture, raw, jwt, serviceCredential, smtpCredential, message.HtmlBody!, message.Subject!);
        }
    }
    private sealed class CapturedLogs : ILoggerProvider
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => new Capture(Entries);
        public void Dispose() { }
        private sealed class Capture(ConcurrentQueue<string> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel level) => true;
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter)
                => entries.Enqueue(formatter(state, error) + error?.ToString());
        }
    }
    [Fact,Trait("Suite","API")]
    public async Task Test_endpoint_calls_controlled_connection_auth_returns_sanitized_outcomes_and_never_sends_or_changes_activation()
    {
        await using var fixture=new PostgresFixture();await fixture.InitializeAsync();var transport=new ControlledTransport();
        await using var host=Host(fixture,transport:transport);using var client=host.CreateClient();client.DefaultRequestHeaders.Add("X-Test-Actor","SUPER_ADMIN");
        var empty=await (await client.PostAsync("/api/admin/email-configuration/test",null)).Content.ReadFromJsonAsync<ValidationView>(Json);
        Assert.False(empty!.ConfigurationValid);Assert.False(empty.ConnectionVerified);Assert.Equal("CONFIGURATION_INVALID",empty.Status);Assert.Equal(0,transport.Verifications);
        var providers=await client.GetFromJsonAsync<ProviderView[]>("/api/admin/email-configuration/providers",Json);var provider=providers!.Single(p=>p.ProviderCode=="SMTP");
        var secret=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        var saved=await (await client.PutAsJsonAsync("/api/admin/email-configuration",new SaveEmailConfiguration(provider.NotificationProviderId,null,
            "mail.example.test",2525,SmtpSecurityMode.STARTTLS,EmailAuthType.USER_PASSWORD,"mailer@example.test",secret,"sender@example.test","Sender",null),Json)).Content.ReadFromJsonAsync<EmailConfigurationView>(Json);
        foreach(var category in new[]{TransportCategory.Success,TransportCategory.AuthenticationFailed,TransportCategory.ConnectionFailed,TransportCategory.TlsFailed,TransportCategory.Timeout,TransportCategory.ProviderError,TransportCategory.EncryptionUnavailable})
        {
            transport.Category=category;var response=await client.PostAsync("/api/admin/email-configuration/test",null);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            var text=await response.Content.ReadAsStringAsync();Assert.DoesNotContain(secret,text);Assert.DoesNotContain("credentialCiphertext",text);Assert.DoesNotContain("credentialKeyVersion",text);
            var result=await response.Content.ReadFromJsonAsync<ValidationView>(Json);Assert.True(result!.ConfigurationValid);Assert.Equal(category==TransportCategory.Success,result.ConnectionVerified);
            Assert.Equal(category==TransportCategory.Success?"SMTP_VERIFIED":new EmailTransportResult(category).Code,result.Status);
        }
        Assert.Equal(7,transport.Verifications);Assert.Equal(0,transport.Sends);Assert.Equal("mail.example.test",transport.LastConfiguration!.Host);
        foreach(var actor in new string?[]{null,"ASSOCIATION_ADMIN","BUSINESS_OWNER","CUSTOM_STAFF"})
        {
            client.DefaultRequestHeaders.Remove("X-Test-Actor");if(actor is not null)client.DefaultRequestHeaders.Add("X-Test-Actor",actor);
            Assert.Equal(actor is null?HttpStatusCode.Unauthorized:HttpStatusCode.Forbidden,(await client.PostAsync("/api/admin/email-configuration/test",null)).StatusCode);
        }
        Assert.Equal(7,transport.Verifications);client.DefaultRequestHeaders.Remove("X-Test-Actor");client.DefaultRequestHeaders.Add("X-Test-Actor","SUPER_ADMIN");
        var active=await (await client.PostAsJsonAsync("/api/admin/email-configuration/activate",new ConfigurationVersion(saved!.Version),Json)).Content.ReadFromJsonAsync<EmailConfigurationView>(Json);
        Assert.Equal(CatalogStatus.ACTIVE,active!.Status);Assert.Equal(7,transport.Verifications);
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync("/api/send-email",new{})).StatusCode);
        foreach(var route in new[]{"/health","/health/live","/health/ready"})Assert.Equal(HttpStatusCode.OK,(await client.GetAsync(route)).StatusCode);
        await using var db=fixture.Context();Assert.Empty(await db.DeliveryAttempts.ToListAsync());Assert.Empty(await db.Notifications.ToListAsync());
        Assert.Equal(active.Version,(await db.EmailConfigurations.SingleAsync()).Version);
    }
}
