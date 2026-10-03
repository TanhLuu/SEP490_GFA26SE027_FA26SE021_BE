using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.Notification.API.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static BizConnect.Notification.IntegrationTests.AdministrationTestSupport;

namespace BizConnect.Notification.IntegrationTests;

public sealed class IamIdentityApiTests
{
    [Fact, Trait("Suite", "API")]
    public async Task Runtime_adapter_uses_live_IAM_authority_denies_other_roles_revocation_and_safe_dependency_failures()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync();
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)); var boundary = new IamBoundary(token);
        await using var host = Host(fixture, verifiedIdentity: false).WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string,string?>
            { ["IamIdentity:BaseUrl"] = "https://iam.example.test/" }));
            builder.ConfigureServices(services => services.AddHttpClient<ITrustedNotificationIdentity, IamNotificationIdentity>()
                .ConfigurePrimaryHttpMessageHandler(() => boundary).RemoveAllLoggers());
        });
        using var client = host.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        foreach (var role in new[] { "SUPER_ADMIN", "ASSOCIATION_ADMIN", "BUSINESS_OWNER", "CUSTOM", "NONE", "CUSTOM_SUPER_ADMIN" })
        {
            boundary.Mode = role;
            var response = await client.GetAsync("/api/admin/email-configuration");
            Assert.Equal(role == "SUPER_ADMIN" ? HttpStatusCode.OK : HttpStatusCode.Forbidden, response.StatusCode);
            Assert.False((await response.Content.ReadAsStringAsync()).Contains(token, StringComparison.Ordinal));
        }
        boundary.Mode = "SUPER_ADMIN"; Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/email-templates")).StatusCode);
        boundary.Mode = "NONE"; Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/email-templates")).StatusCode);
        foreach (var mode in new[] { "REVOKED", "EXPIRED", "UNAVAILABLE", "TIMEOUT", "MALFORMED", "WRONG_SCOPE" })
        {
            boundary.Mode = mode; var response = await client.GetAsync("/api/admin/email-configuration");
            Assert.Equal(mode is "REVOKED" or "EXPIRED" ? HttpStatusCode.Unauthorized : HttpStatusCode.ServiceUnavailable, response.StatusCode);
            var content = await response.Content.ReadAsStringAsync();
            Assert.False(content.Contains(token, StringComparison.Ordinal)); Assert.False(content.Contains("upstream-private", StringComparison.Ordinal));
        }
        client.DefaultRequestHeaders.Authorization = null; client.DefaultRequestHeaders.Add("X-Role", "SUPER_ADMIN");
        var calls = boundary.Calls;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/email-configuration")).StatusCode);
        Assert.Equal(calls, boundary.Calls); Assert.True(boundary.BearerMatched);
        await using var db = fixture.Context(); Assert.Empty(db.InboxMessages); Assert.Empty(db.OutboxMessages);
    }
    private sealed class IamBoundary(string token) : HttpMessageHandler
    {
        public string Mode { get; set; } = "SUPER_ADMIN";
        public int Calls { get; private set; }
        public bool BearerMatched { get; private set; } = true;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++; BearerMatched &= request.Headers.Authorization?.Parameter == token;
            if (Mode == "UNAVAILABLE") throw new HttpRequestException("upstream-private " + token);
            if (Mode == "TIMEOUT") throw new TaskCanceledException("upstream-private " + token);
            if (Mode is "REVOKED" or "EXPIRED") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
            { Content = new StringContent("upstream-private " + token) });
            if (Mode == "MALFORMED") return Json("{ upstream-private");
            if (request.RequestUri!.AbsolutePath == "/api/accounts/me")
                return Json(JsonSerializer.Serialize(new { accountId = Actor, status = "ACTIVE" }));
            Assert.Equal("/api/accounts/me/permissions?scopeType=PLATFORM", request.RequestUri.PathAndQuery);
            object[] roles = Mode == "NONE" ? [] : [new { code = Mode == "CUSTOM_SUPER_ADMIN" ? "SUPER_ADMIN" : Mode,
                type = Mode is "CUSTOM" or "CUSTOM_SUPER_ADMIN" ? "CUSTOM" : "SYSTEM" }];
            return Json(JsonSerializer.Serialize(new { scopeType = Mode == "WRONG_SCOPE" ? "TENANT" : "PLATFORM", scopeId = (Guid?)null, roles }));
        }
        private static Task<HttpResponseMessage> Json(string text) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent(text, Encoding.UTF8, "application/json") });
    }
}
