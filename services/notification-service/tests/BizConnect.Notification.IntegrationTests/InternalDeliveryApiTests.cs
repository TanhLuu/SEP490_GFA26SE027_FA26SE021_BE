using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.Notification.API.Controllers;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Domain.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static BizConnect.Notification.IntegrationTests.AdministrationTestSupport;

namespace BizConnect.Notification.IntegrationTests;

public sealed class InternalDeliveryApiTests
{
    private static string Credential() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static InternalEmailDelivery Request(string marker, Guid? account = null, string code = "ASSOCIATION_STAFF_INVITATION") => new()
    {
        RequestId = Guid.NewGuid(), TemplateCode = code, Locale = "vi-VN", RecipientAccountId = account,
        RecipientEmail = "invitee@example.test", CorrelationId = Guid.NewGuid().ToString("N"),
        TemplateVariables = [new("actionUrl", "https://app.example.test/action?token=" + marker), new("expiresAt", "2030-01-01T00:00:00Z"),
            new("displayName", "Invitee"), new("inviterDisplayName", "Verified inviter"), new("roleName", "Staff")]
    };
    [Fact, Trait("Suite", "API")]
    public async Task Internal_route_requires_separate_IAM_credential_rejects_user_roles_and_free_form_payloads_and_stays_out_of_Swagger()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync(); var secret = Credential(); var rotated = Credential();
        await using var host = Host(fixture).WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string,string?> { ["InternalEmail:Credentials:current"] = secret, ["InternalEmail:Credentials:next"] = rotated })));
        using var client = host.CreateClient(); var request = Request("marker-" + Guid.NewGuid().ToString("N"));
        foreach (var authority in new[] { "NONE", "USER", "ROLE_HEADER", "SERVICE_NAME", "WRONG", "MISSING_KEY", "UNKNOWN_KEY" })
        {
            client.DefaultRequestHeaders.Clear();
            if (authority == "USER") { client.DefaultRequestHeaders.Add("X-Test-Actor", "SUPER_ADMIN"); client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Credential()); }
            if (authority == "ROLE_HEADER") client.DefaultRequestHeaders.Add("X-Role", "SUPER_ADMIN");
            if (authority == "SERVICE_NAME") client.DefaultRequestHeaders.Add("X-Service-Name", "iam-service");
            if (authority is "WRONG" or "MISSING_KEY" or "UNKNOWN_KEY") client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.CredentialHeader, authority == "WRONG" ? Credential() : secret);
            if (authority is "WRONG" or "UNKNOWN_KEY") client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.KeyHeader, authority == "UNKNOWN_KEY" ? "unknown" : "current");
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json)).StatusCode);
        }
        foreach (var key in new[] { (Id: "current", Value: secret), (Id: "next", Value: rotated) })
        {
            client.DefaultRequestHeaders.Clear(); client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.KeyHeader, key.Id);
            client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.CredentialHeader, key.Value);
            var response = await client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode); var text = await response.Content.ReadAsStringAsync();
            Assert.True(text.Contains("EMAIL_CONFIGURATION_NOT_ACTIVE", StringComparison.Ordinal)); Assert.False(text.Contains(secret, StringComparison.Ordinal));
        }
        // External key ring changes take effect on the next request; removed credentials grant no residual authority.
        host.Services.GetRequiredService<IConfiguration>()["InternalEmail:Credentials:current"] = null;
        client.DefaultRequestHeaders.Clear(); client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.KeyHeader, "current");
        client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.CredentialHeader, secret);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json)).StatusCode);
        client.DefaultRequestHeaders.Clear(); client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.KeyHeader, "next");
        client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.CredentialHeader, rotated);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/internal/email-deliveries", new { request.RequestId, subject = "Forbidden", html = "Forbidden" }, Json)).StatusCode);
        var swagger = await client.GetStringAsync("/swagger/v1/swagger.json"); Assert.DoesNotContain("/api/internal/email-deliveries", swagger);
        await using var db = fixture.Context(); Assert.Empty(await db.DeliveryAttempts.ToListAsync());
    }
    [Fact, Trait("Suite", "API")]
    public async Task Authenticated_transient_delivery_handles_new_invitees_duplicates_distinct_attempts_and_failure_without_secret_persistence()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync(); var key = Credential();
        var cipher = new CredentialCipher(new Keys()); await EmailDeliveryPersistenceTests.Prepare(fixture, cipher, Credential());
        await using var db = fixture.Context(); var template = await db.NotificationTemplates.SingleAsync(t => t.Code == "ASSOCIATION_STAFF_INVITATION_EMAIL");
        var version = await Run(fixture, cipher, admin => admin.CreateTemplateVersion(template.NotificationTemplateId,
            new("vi-VN", "Association invitation", "<p>{{inviterDisplayName}} invited you as {{roleName}}</p><a href=\"{{actionUrl}}\">Accept</a>{{expiresAt}}"), default));
        await Run(fixture, cipher, admin => admin.SetTemplateVersionActive(template.NotificationTemplateId, version.TemplateVersionId, new(null), default));
        var transport = new MemoryTransport();
        await using var host = Host(fixture, transport: transport).WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string,string?> { ["InternalEmail:Credentials:current"] = key })));
        using var client = host.CreateClient(); client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.KeyHeader, "current");
        client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.CredentialHeader, key);
        var marker = "RAW-INVITATION-NOT-PERSIST-" + Guid.NewGuid().ToString("N"); var request = Request(marker);
        client.DefaultRequestHeaders.Add("X-Correlation-ID", request.CorrelationId);
        // Two HTTP scopes share only PostgreSQL. Hold the first SMTP operation to observe a durable PENDING claim.
        transport.Hold = true;
        var firstCall = client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json);
        await transport.Started.Task.WaitAsync(TimeSpan.FromSeconds(15));
        try
        {
            using var concurrent = await client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json);
            var pending = await concurrent.Content.ReadFromJsonAsync<EmailDeliveryResult>(Json);
            Assert.Equal(HttpStatusCode.OK, concurrent.StatusCode); Assert.Equal("EMAIL_DELIVERY_IN_PROGRESS", pending!.Code);
            Assert.False(pending.Accepted); Assert.Single(transport.Messages);
        }
        finally { transport.Release.TrySetResult(); }
        using var firstResponse = await firstCall;
        Assert.True((await firstResponse.Content.ReadFromJsonAsync<EmailDeliveryResult>(Json))!.Accepted);
        for (var replay = 0; replay < 2; replay++)
        {
            var response = await client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = await response.Content.ReadFromJsonAsync<EmailDeliveryResult>(Json); Assert.True(result!.Accepted); Assert.Equal(request.RequestId, result.RequestId);
            Assert.Equal(request.CorrelationId, response.Headers.GetValues("X-Correlation-ID").Single());
            Assert.False((await response.Content.ReadAsStringAsync()).Contains(marker, StringComparison.Ordinal));
        }
        Assert.Single(transport.Messages); Assert.True(transport.Messages[0].HtmlBody.Contains(marker, StringComparison.Ordinal));
        Assert.Null((await db.NotificationRecipients.SingleAsync()).AccountId);
        await EmailDeliveryPersistenceTests.AssertNotInDatabase(fixture, marker, transport.Messages[0].HtmlBody, key);
        var second = Request("RAW-FAILED-NOT-PERSIST-" + Guid.NewGuid().ToString("N")); transport.Fail = true;
        client.DefaultRequestHeaders.Remove("X-Correlation-ID"); client.DefaultRequestHeaders.Add("X-Correlation-ID", second.CorrelationId);
        for (var replay = 0; replay < 2; replay++)
        {
            var response = await client.PostAsJsonAsync("/api/internal/email-deliveries", second, Json);
            var result = await response.Content.ReadFromJsonAsync<EmailDeliveryResult>(Json); Assert.False(result!.Accepted); Assert.Equal("SMTP_CONNECTION_FAILED", result.Code);
        }
        Assert.Equal(2, transport.Messages.Count); Assert.Equal(2, await db.DeliveryAttempts.CountAsync());
        Assert.Equal(1, await db.DeliveryAttempts.CountAsync(a => a.Status == DeliveryStatus.FAILED));
        await EmailDeliveryPersistenceTests.AssertNotInDatabase(fixture, second.TemplateVariables.Single(v => v.Name == "actionUrl").Value!, transport.Messages[1].HtmlBody, key);
        Assert.Empty(await db.InboxMessages.ToListAsync()); Assert.Empty(await db.OutboxMessages.ToListAsync());
    }
    private sealed class MemoryTransport : IEmailTransport
    {
        public List<TransientEmail> Messages { get; } = [];
        public bool Fail { get; set; }
        public bool Hold { get; set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<EmailTransportResult> VerifyAsync(EmailConnection configuration, CancellationToken ct) => Task.FromResult(new EmailTransportResult(TransportCategory.Success));
        public async Task<EmailTransportResult> SendAsync(EmailConnection configuration, TransientEmail message, CancellationToken ct)
        { lock (Messages) { Messages.Add(message); } Started.TrySetResult(); if (Hold) await Release.Task.WaitAsync(ct);
            return new EmailTransportResult(Fail ? TransportCategory.ConnectionFailed : TransportCategory.Success); }
    }
}
