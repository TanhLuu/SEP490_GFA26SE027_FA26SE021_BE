using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.Notification.API.Controllers;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Xunit;
using static BizConnect.Notification.IntegrationTests.AdministrationTestSupport;
namespace BizConnect.Notification.IntegrationTests;
public sealed class MembershipInvitationEmailTests
{
    private sealed class MemoryTransport : IEmailTransport
    {
        public List<TransientEmail> Messages { get; } = [];
        public List<EmailConnection> Connections { get; } = [];
        public Task<EmailTransportResult> VerifyAsync(EmailConnection configuration, CancellationToken ct) => Task.FromResult(new EmailTransportResult(TransportCategory.Success));
        public Task<EmailTransportResult> SendAsync(EmailConnection configuration, TransientEmail message, CancellationToken ct)
        { Connections.Add(configuration); Messages.Add(message); return Task.FromResult(new EmailTransportResult(TransportCategory.Success)); }
    }
    [Fact]
    public async Task Company_only_template_trust_idempotency_and_safe_delivery_preserve_IAM_boundary()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync();
        var cipher = new CredentialCipher(new Keys()); await EmailDeliveryPersistenceTests.Prepare(fixture, cipher, "controlled-smtp-only");
        await using var db = fixture.Context(); var template = await db.NotificationTemplates.SingleAsync(x => x.Code == "MEMBERSHIP_INVITATION_EMAIL");
        var version = await db.NotificationTemplateVersions.SingleAsync(x => x.NotificationTemplateId == template.NotificationTemplateId);
        await Run(fixture, cipher, s => s.SetTemplateVersionActive(template.NotificationTemplateId, version.TemplateVersionId, new(null), default));
        var companyKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)); var iamKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var transport = new MemoryTransport();
        await using var host = Host(fixture, transport: transport).WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["CompanyInternalEmail:Credentials:company"] = companyKey, ["InternalEmail:Credentials:iam"] = iamKey })));
        using var client = host.CreateClient(); var path = "/api/internal/company/membership-invitation-email";
        var request = new InternalEmailDelivery { RequestId = Guid.NewGuid(), TemplateCode = "MEMBERSHIP_INVITATION", Locale = "vi-VN",
            RecipientAccountId = Guid.NewGuid(), RecipientEmail = "owner@example.test", RecipientDisplayName = "Business Owner",
            CorrelationId = Guid.NewGuid().ToString("D"), TemplateVariables = [new("displayName", "Business Owner"), new("companyName", "Approved Company"),
                new("actionUrl", "https://app.example.test/business/membership-invitations")] };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(path, request, Json)).StatusCode);
        client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.KeyHeader, "iam"); client.DefaultRequestHeaders.Add(InternalDeliveryAuthentication.CredentialHeader, iamKey);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(path, request, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json)).StatusCode);
        client.DefaultRequestHeaders.Clear(); client.DefaultRequestHeaders.Add(CompanyDeliveryAuthentication.KeyHeader, "company");
        client.DefaultRequestHeaders.Add(CompanyDeliveryAuthentication.CredentialHeader, companyKey); client.DefaultRequestHeaders.Add("X-Correlation-ID", request.CorrelationId);
        var first = await client.PostAsJsonAsync(path, request, Json); Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var result = (await first.Content.ReadFromJsonAsync<EmailDeliveryResult>(Json))!; Assert.Equal(DeliveryStatus.SENT, result.Status);
        var replay = (await (await client.PostAsJsonAsync(path, request, Json)).Content.ReadFromJsonAsync<EmailDeliveryResult>(Json))!;
        Assert.Equal(result.DeliveryAttemptId, replay.DeliveryAttemptId); Assert.Single(transport.Messages); Assert.Equal(GlobalSmtp.ProviderId, Assert.Single(transport.Connections).ProviderId);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/internal/email-deliveries", request, Json)).StatusCode);
        var wrongTemplate = new InternalEmailDelivery { RequestId = Guid.NewGuid(), TemplateCode = "PASSWORD_RESET" };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, wrongTemplate, Json)).StatusCode);
        Assert.DoesNotContain(path, await client.GetStringAsync("/swagger/v1/swagger.json"));
        await EmailDeliveryPersistenceTests.AssertNotInDatabase(fixture, companyKey, iamKey, request.RecipientEmail, request.TemplateVariables.Last().Value!);
    }
}
