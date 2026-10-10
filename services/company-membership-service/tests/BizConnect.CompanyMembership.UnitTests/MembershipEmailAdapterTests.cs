using System.Net;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipEmailAdapterTests
{
    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "EmailAdapterTests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Transport : HttpMessageHandler
    {
        public List<(Uri Url, string Key, string Correlation, string Body)> Requests { get; } = [];
        public bool InvalidResponse { get; set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if(request.Content?.Headers.ContentType?.MediaType=="application/grpc") return new(HttpStatusCode.ServiceUnavailable){Version=HttpVersion.Version20};

            Requests.Add((request.RequestUri!, request.Headers.GetValues("X-Company-Delivery-KeyId").Single(),
                request.Headers.GetValues("X-Correlation-ID").Single(), await request.Content!.ReadAsStringAsync(ct)));
            Assert.False(request.Headers.Contains("X-IAM-Delivery-Credential"));
            Assert.Null(request.Headers.Authorization);
            using var json = JsonDocument.Parse(Requests[^1].Body);
            var requestId = json.RootElement.GetProperty("requestId").GetGuid();
            return new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new
            {
                requestId = InvalidResponse ? Guid.NewGuid() : requestId,
                deliveryAttemptId = Guid.NewGuid(), code = "EMAIL_SENT"
            })) };
        }
    }

    [Fact]
    public async Task Invitation_email_preserves_recipient_correlation_and_retry_identity_with_dedicated_trust()
    {
        var settings = new Dictionary<string, string?>
        {
            ["NotificationMembership:BaseUrl"] = "https://notification.example.test/",
            ["NotificationMembership:AllowedAuthority"] = "notification.example.test",
            ["NotificationMembership:WebOrigin"] = "http://localhost:5173/",
            ["NotificationMembership:KeyId"] = "company-test-key",
            ["NotificationMembership:Credential"] = "unit-test-only-not-a-real-credential-123"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var transport = new Transport();
        using var adapter = new NotificationMembershipInvitationClient(new HttpClient(transport), config, new Environment());
        var invitation = new MembershipInvitation { InvitationId = Guid.NewGuid(), CompanyId = Guid.NewGuid(), TenantId = Guid.NewGuid() };
        var company = new Company { CompanyId = invitation.CompanyId, DisplayName = "Example Company" };
        var owner = new CompanyOwnerRecipient(company.CompanyId, Guid.NewGuid(), "owner@example.test", "Owner");
        await adapter.SendAsync(invitation, company, [owner, owner], default);
        await adapter.SendAsync(invitation, company, [owner], default);
        Assert.Equal(2, transport.Requests.Count);
        var first = transport.Requests[0];
        Assert.Equal("https://notification.example.test/api/internal/company/membership-invitation-email", first.Url.AbsoluteUri);
        Assert.Equal("company-test-key", first.Key);
        Assert.Equal(invitation.InvitationId.ToString("D"), first.Correlation);
        Assert.Equal(first.Body, transport.Requests[1].Body);
        using var body = JsonDocument.Parse(first.Body);
        Assert.Equal("MEMBERSHIP_INVITATION", body.RootElement.GetProperty("templateCode").GetString());
        Assert.False(body.RootElement.TryGetProperty("locale", out _));
        Assert.Equal(owner.AccountId, body.RootElement.GetProperty("recipientAccountId").GetGuid());
        Assert.Equal(owner.Email, body.RootElement.GetProperty("recipientEmail").GetString());
        Assert.Contains(body.RootElement.GetProperty("templateVariables").EnumerateArray(), x =>
            x.GetProperty("name").GetString() == "actionUrl" && x.GetProperty("value").GetString() == "http://localhost:5173/business/membership-invitations");
        transport.InvalidResponse = true;
        Assert.Equal("MEMBERSHIP_EMAIL_INVALID_RESPONSE", (await Assert.ThrowsAsync<BusinessException>(() =>
            adapter.SendAsync(invitation, company, [owner], default))).Code);
        config["NotificationMembership:BaseUrl"] = "http://notification.example.test/";
        Assert.Equal("MEMBERSHIP_EMAIL_NOT_CONFIGURED", (await Assert.ThrowsAsync<BusinessException>(() =>
            adapter.SendAsync(invitation, company, [owner], default))).Code);
        Assert.Equal(3, transport.Requests.Count);
    }
}
