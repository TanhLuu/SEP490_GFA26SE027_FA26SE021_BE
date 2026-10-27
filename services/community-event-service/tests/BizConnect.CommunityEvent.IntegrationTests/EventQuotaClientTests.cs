using BizConnect.CommunityEvent.Domain;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class EventQuotaClientTests
{
    [Fact]
    public async Task SignedPlatformPolicyValidatesTenantTimeAndOperationalState_AndUnavailableNeverMeansUnlimited()
    {
        using var rsa = RSA.Create(2048);
        await using var host = new ContentTestHost(useEventFake: true);
        var http = new PolicyResponse(host.Tenant, rsa);
        host.IntegrationConfigure = b => {
            b.UseSetting("PlatformCapabilities:BaseUrl", "https://platform.test/");
            b.UseSetting("PlatformCapabilities:AllowedAuthority", "platform.test");
            b.UseSetting("CommunityLookupServiceAuthentication:Issuer", "quota-tests");
            b.UseSetting("CommunityLookupServiceAuthentication:KeyId", "community-quota-tests");
            b.UseSetting("CommunityLookupServiceAuthentication:PrivateKeyPem", rsa.ExportPkcs8PrivateKeyPem());
            b.ConfigureServices(s => {
                s.RemoveAll<IEventQuotaPolicy>(); s.AddScoped<IEventQuotaPolicy, PlatformEventQuotaClient>();
                s.AddHttpClient<CommunityPrivateClient>().ConfigurePrimaryHttpMessageHandler(() => http);
            });
        };
        using var initialized = await host.InitializeAsync();
        using var admin = host.Client(eventPermissions: true);
        admin.DefaultRequestHeaders.Add("X-Correlation-ID", "quota-chain");
        var path = $"/api/tenants/{host.Tenant}/events";
        Assert.Equal(1, (await admin.GetFromJsonAsync<EventQuotaUsage>(path + "/quota-usage"))!.LimitValue);
        foreach (var mode in new[] { "wrong-tenant", "expired", "outage" })
        {
            http.Mode = mode;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.GetAsync(path + "/quota-usage")).StatusCode);
        }
        http.Mode = "inactive";
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(path + "/quota-usage")).StatusCode);
        http.Mode = "outage";
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.PostAsJsonAsync(path, new EventConfiguration("No bypass", now.AddDays(1), now.AddDays(1).AddHours(1), ContentVisibility.PUBLIC))).StatusCode);
        await using var db = host.NewDb(); Assert.Empty(db.Events);
    }
    private sealed class PolicyResponse(Guid tenant, RSA rsa) : HttpMessageHandler
    {
        public string Mode { get; set; } = "valid";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal($"/api/internal/quotas/tenants/{tenant:D}/EVENTS_PER_MONTH", request.RequestUri!.AbsolutePath);
            Assert.Equal("quota-chain", request.Headers.GetValues("X-Correlation-ID").Single());
            var principal = new JwtSecurityTokenHandler().ValidateToken(request.Headers.Authorization!.Parameter, new() {
                ValidIssuer = "quota-tests", ValidAudience = "platform-tenant-service", IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = "community-quota-tests" },
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidateLifetime = true, ClockSkew = TimeSpan.Zero
            }, out var token);
            Assert.Equal("community-event-service", ((JwtSecurityToken)token).Subject);
            Assert.Equal("community.lookup.read", principal.FindFirst("scope")!.Value);
            Assert.Equal(tenant.ToString("D"), principal.FindFirst("tenant_id")!.Value);
            if (Mode == "outage") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                tenantId = Mode == "wrong-tenant" ? Guid.NewGuid() : tenant, code = "EVENTS_PER_MONTH", operational = Mode != "inactive", limitValue = 1,
                evaluatedAt = now.AddSeconds(-1), validUntil = Mode == "expired" ? now.AddSeconds(-0.5) : now.AddSeconds(5)
            }) });
        }
    }
}
