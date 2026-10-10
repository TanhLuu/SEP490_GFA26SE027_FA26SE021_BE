using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Notification;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BizConnect.IAM.IntegrationTests.Accounts;

public sealed class NotificationEmailSenderTests
{
    private sealed class EnvironmentStub : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class Receiver : HttpMessageHandler
    {
        public List<JsonElement> Bodies { get; } = [];
        public Func<HttpRequestMessage, Task>? Observe { get; set; }
        public bool Fail { get; set; }
        public Exception? ObservationFailure { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Content?.Headers.ContentType?.MediaType == "application/grpc")
            {
                // This receiver exercises REST fallback, not a malformed/non-gRPC response.
                var unavailable = new HttpResponseMessage(HttpStatusCode.OK) { Version = new Version(2, 0), Content = new ByteArrayContent([]) };
                unavailable.Content.Headers.ContentType = new("application/grpc");
                unavailable.TrailingHeaders.Add("grpc-status", "12"); // UNIMPLEMENTED is an allowed fallback.
                return unavailable;
            }
            Assert.Equal("https://notification.example.test/api/internal/email-deliveries", request.RequestUri!.AbsoluteUri);
            Assert.Null(request.Headers.Authorization);
            Assert.Equal("iam-email-v1", request.Headers.GetValues("X-IAM-Delivery-KeyId").Single());
            Assert.Equal(new string('x', 40), request.Headers.GetValues("X-IAM-Delivery-Credential").Single());
            var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement.Clone();
            Bodies.Add(body);
            Assert.Equal(body.GetProperty("correlationId").GetString(), request.Headers.GetValues("X-Correlation-ID").Single());
            if (Observe is not null)
            {
                try { await Observe(request); }
                catch (Exception error) { ObservationFailure = error; throw; }
            }
            if (Fail) throw new HttpRequestException("secret-token-must-not-be-logged");
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { requestId = body.GetProperty("requestId").GetGuid(),
                deliveryAttemptId = Guid.NewGuid(), status = "SENT", code = "SMTP_ACCEPTED" }) };
        }
    }
    private static NotificationEmailOptions Config() => new() { Enabled = true, BaseUrl = "https://notification.example.test/",
        WebBaseUrl = "https://web.example.test/", KeyId = "iam-email-v1", Credential = new string('x', 40) };
    [Fact]
    public async Task Administrator_welcome_uses_existing_private_delivery_and_does_not_log_temporary_password()
    {
        var receiver = new Receiver(); using var http = new HttpClient(receiver);
        var logs = new CapturingLogs();
        var sender = new NotificationEmailSender(http, Options.Create(Config()), new EnvironmentStub(), new TypedLogger(logs));
        var command = Guid.NewGuid(); var account = Guid.NewGuid();
        const string temporaryPassword = "Aa1!welcome-test-secret";
        Assert.True(await sender.SendAdministratorWelcomeAsync(command, account, "admin@example.test", "Admin", temporaryPassword, default));
        var body = Assert.Single(receiver.Bodies);
        Assert.False(body.TryGetProperty("locale", out _));
        Assert.Equal(command, body.GetProperty("requestId").GetGuid());
        Assert.Equal(account, body.GetProperty("recipientAccountId").GetGuid());
        Assert.Equal("ASSOCIATION_ADMIN_WELCOME", body.GetProperty("templateCode").GetString());
        var variables = body.GetProperty("templateVariables").EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString()!, x => x.GetProperty("value").GetString());
        Assert.Equal(temporaryPassword, variables["temporaryPassword"]);
        Assert.Equal("https://web.example.test/login", variables["actionUrl"]);
        receiver.Fail = true;
        Assert.False(await sender.SendAdministratorWelcomeAsync(command, account, "admin@example.test", "Admin", temporaryPassword, default));
        Assert.DoesNotContain(logs.Entries, x => x.Contains(temporaryPassword) || x.Contains("admin@example.test"));
    }
    [Fact]
    public async Task Sender_preserves_contract_expiry_encoding_and_logical_replay_identity_without_logging_secrets()
    {
        var receiver = new Receiver(); using var http = new HttpClient(receiver);
        var logs = new CapturingLogs(); var sender = new NotificationEmailSender(http, Options.Create(Config()), new EnvironmentStub(), new TypedLogger(logs));
        var account = Guid.NewGuid(); var expiry = DateTimeOffset.Parse("2026-10-08T01:02:03Z"); const string token = "secret-token/+?=";
        await sender.SendAsync(account, "account@example.test", "Name", AccountActionTokenPurpose.EMAIL_VERIFICATION, token, expiry, default);
        await sender.SendAsync(account, "account@example.test", "Name", AccountActionTokenPurpose.EMAIL_VERIFICATION, token, expiry, default);
        await sender.SendAsync(account, "account@example.test", "Name", AccountActionTokenPurpose.PASSWORD_RESET, token, expiry, default);
        var invitation = Guid.NewGuid(); await sender.SendInvitationAsync(invitation, "staff@example.test", "Inviter", "Staff", ScopeType.TENANT, Guid.NewGuid(), token, expiry, default);
        Assert.Equal(receiver.Bodies[0].GetProperty("requestId").GetGuid(), receiver.Bodies[1].GetProperty("requestId").GetGuid());
        Assert.NotEqual(receiver.Bodies[0].GetProperty("requestId").GetGuid(), receiver.Bodies[2].GetProperty("requestId").GetGuid());
        Assert.Equal(invitation, receiver.Bodies[3].GetProperty("requestId").GetGuid());
        foreach (var (body, path) in receiver.Bodies.Zip(new[] { "verify-email", "verify-email", "reset-password", "accept-invitation" }))
        {
            var variables = body.GetProperty("templateVariables").EnumerateArray().ToDictionary(v => v.GetProperty("name").GetString()!, v => v.GetProperty("value").GetString());
            Assert.Equal("https://web.example.test/" + path + "?token=" + Uri.EscapeDataString(token), variables["actionUrl"]);
            Assert.Equal(expiry, DateTimeOffset.Parse(variables["expiresAt"]!));
        }
        Assert.Equal(account, receiver.Bodies[0].GetProperty("recipientAccountId").GetGuid());
        Assert.Equal(JsonValueKind.Null, receiver.Bodies[3].GetProperty("recipientAccountId").ValueKind);
        Assert.DoesNotContain(receiver.Bodies[3].GetProperty("templateVariables").EnumerateArray(),
            v => v.GetProperty("name").GetString() == "associationName");
        receiver.Fail = true;
        await sender.SendAsync(account, "account@example.test", "Name", AccountActionTokenPurpose.PASSWORD_RESET, token, expiry, default);
        Assert.Contains(logs.Entries, x => x.Contains("UNCONFIRMED"));
        Assert.DoesNotContain(logs.Entries, x => x.Contains(token) || x.Contains("example.test") || x.Contains(new string('x', 40)));
    }
    [Fact, Trait("Category", "Persistence")]
    public async Task Legitimate_account_actions_are_committed_before_HTTP_and_failure_preserves_generic_responses()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync();
        await using var source = new AccountApiFactory(fixture);
        var receivers = new List<Receiver>();
        var unavailable = false;
        await using var api = source.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAccountActionMessageSender>();
            services.AddScoped<IAccountActionMessageSender>(sp =>
            {
                var db = sp.GetRequiredService<IAMDbContext>();
                var tokens = sp.GetRequiredService<ISecureTokenService>();
                var receiver = new Receiver { Fail = unavailable, Observe = async request =>
                {
                    Assert.Null(db.Database.CurrentTransaction);
                    using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                    var body = json.RootElement;
                    var url = body.GetProperty("templateVariables").EnumerateArray()
                        .Single(v => v.GetProperty("name").GetString() == "actionUrl").GetProperty("value").GetString()!;
                    var hash = tokens.Hash(QueryHelpers.ParseQuery(new Uri(url).Query)["token"].ToString());
                    // A separate connection must see the authoritative token before the remote call.
                    await using var committed = fixture.CreateContext();
                    var saved = await committed.AccountActionTokens.SingleAsync(t => t.TokenHash == hash);
                    Assert.Equal(body.GetProperty("recipientAccountId").GetGuid(), saved.AccountId);
                    Assert.Null(saved.ConsumedAt); Assert.Null(saved.InvalidatedAt);
                } };
                receivers.Add(receiver);
                return new NotificationEmailSender(new HttpClient(receiver), Options.Create(Config()),
                    new EnvironmentStub(), new TypedLogger(source.Logs));
            });
        }));
        using var client = api.CreateClient();
        var email = Guid.NewGuid().ToString("N") + "@example.test";
        using var register = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "BoundaryTest42!", displayName = "Boundary test" });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        source.Clock.Advance(TimeSpan.FromMinutes(2));
        using var resend = await client.PostAsJsonAsync("/api/auth/resend-verification", new { email });
        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        string Token(JsonElement body) => QueryHelpers.ParseQuery(new Uri(body.GetProperty("templateVariables").EnumerateArray()
            .Single(v => v.GetProperty("name").GetString() == "actionUrl").GetProperty("value").GetString()!).Query)["token"].ToString();
        var messages = receivers.SelectMany(r => r.Bodies).ToArray();
        Assert.Equal(2, messages.Length);
        Assert.NotEqual(messages[0].GetProperty("requestId").GetGuid(), messages[1].GetProperty("requestId").GetGuid());
        using var stale = await client.PostAsJsonAsync("/api/auth/verify-email", new { token = Token(messages[0]) });
        Assert.Equal(HttpStatusCode.BadRequest, stale.StatusCode);
        using var verify = await client.PostAsJsonAsync("/api/auth/verify-email", new { token = Token(messages[1]) });
        Assert.Equal(HttpStatusCode.NoContent, verify.StatusCode);
        Assert.All(receivers, receiver => Assert.Null(receiver.ObservationFailure));
        // Throw after the boundary observation to emulate Notification being unavailable.
        receivers.Clear();
        unavailable = true;
        using var forgot = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email });
        using var unknown = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email = "unknown@example.test" });
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        Assert.Equal(forgot.StatusCode, unknown.StatusCode);
        Assert.Equal(await forgot.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        var resetBody = Assert.Single(receivers.SelectMany(r => r.Bodies));
        var resetToken = Token(resetBody);
        Assert.DoesNotContain(resetToken, await forgot.Content.ReadAsStringAsync());
        using var reset = await client.PostAsJsonAsync("/api/auth/reset-password", new { token = resetToken, newPassword = "ReplacementTest43!" });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        using var replay = await client.PostAsJsonAsync("/api/auth/reset-password", new { token = resetToken, newPassword = "ReplacementTest43!" });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        Assert.All(receivers, receiver => Assert.Null(receiver.ObservationFailure));
        Assert.Contains(source.Logs.Entries, entry => entry.Contains("UNCONFIRMED"));
        Assert.DoesNotContain(source.Logs.Entries, entry => entry.Contains(resetToken));
    }
    [Fact]
    public void Configuration_never_allows_http_in_production_and_only_explicit_loopback_browser_http_in_development()
    {
        var config = Config(); Assert.True(config.IsValid(false)); config.BaseUrl = "http://notification:8080/";
        Assert.False(config.IsValid(true)); config.AllowDevelopmentHttp = true; Assert.True(config.IsValid(true)); Assert.False(config.IsValid(false));
        config.WebBaseUrl = "http://localhost:5173/"; Assert.True(config.IsValid(true));
        config.WebBaseUrl = "http://web.example.test/"; Assert.False(config.IsValid(true));
        config.WebBaseUrl = "https://user:secret@web.example.test/"; Assert.False(config.IsValid(true));
        config.WebBaseUrl = "https://web.example.test/"; config.Credential = null!; Assert.False(config.IsValid(true));
    }
    private sealed class TypedLogger(CapturingLogs logs) : Microsoft.Extensions.Logging.ILogger<NotificationEmailSender>
    {
        private readonly Microsoft.Extensions.Logging.ILogger inner = logs.CreateLogger("sender");
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => inner.BeginScope(state);
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel level) => inner.IsEnabled(level);
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel level, Microsoft.Extensions.Logging.EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter) => inner.Log(level, id, state, error, formatter);
    }
}
