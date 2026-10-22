using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BizConnect.Gateway.Tests;

public sealed class TenantHostBoundaryTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();
    // These are intentionally untrusted fixture payloads. Gateway only restricts host;
    // signature/session authorization remains mandatory at each downstream service.
    private static string Token(Guid? tenant) => "eyJhbGciOiJSUzI1NiJ9." + Convert.ToBase64String(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(tenant is null ? new { sub = "fixture" } as object : new { tenant_id = tenant.Value.ToString() })))
        .TrimEnd('=').Replace('+', '-').Replace('/', '_') + ".fixture-signature";

    private static GatewayFactory Factory(ControlledDownstream upstream) => new(upstream.Address, environment: "Development",
        configurationOverrides: new Dictionary<string, string?> {
            ["TenantHostRouting:BaseDomains:0"] = "localhost",
            ["TenantHostRouting:PlatformOrigin"] = upstream.Address.ToString(),
            ["TenantHostRouting:CacheSeconds"] = "1" });

    private static Task<ControlledDownstream> Upstream(int lookupStatus = 200, Guid? liveTenant = null) => ControlledDownstream.StartAsync(handleRequest: async context =>
    {
        if (context.Request.Path == "/api/accounts/me/tenant-access")
        {
            if (liveTenant is null) context.Response.StatusCode = 204;
            else await context.Response.WriteAsJsonAsync(new { scopeType = "TENANT", scopeId = liveTenant });
        }
        else if (context.Request.Path.StartsWithSegments("/api/public/tenant-sites"))
        {
            context.Response.StatusCode = lookupStatus;
            if (lookupStatus == 200) await context.Response.WriteAsJsonAsync(new { tenantId = A, subdomain = "alpha" });
        }
        else await context.Response.WriteAsync("allowed-downstream");
    });

    [Theory]
    [InlineData("localhost", "/platform-tenant/api/tenants/00000000-0000-0000-0000-000000000001/profile")]
    [InlineData("alpha.localhost", "/platform-tenant/api/public/tenant-sites/alpha")]
    [InlineData("alpha.localhost", "/iam/api/auth/login")]
    [InlineData("alpha.localhost", "/billing-payment/api/billing/payos/webhook")]
    [InlineData("alpha.localhost", "/billing-payment/api/billing/platform-payment-channel")]
    public async Task Root_and_public_routes_keep_existing_behavior(string host, string path)
    {
        await using var upstream = await Upstream(); await using var factory = Factory(upstream);
        using var client = factory.CreateClient(); using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Host = host; request.Headers.Authorization = new("Bearer", Token(B));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Exactly the caller's request is forwarded, with no extra private lookup.
        Assert.Equal(1, upstream.Requests.Count);
    }

    [Fact]
    public async Task Matching_host_is_cached_and_expired_mapping_is_looked_up_again()
    {
        await using var upstream = await Upstream(); await using var factory = Factory(upstream);
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Host = "alpha.localhost:8088";
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(A));
        for (var i = 0; i < 2; i++) Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/platform-tenant/api/tenants/" + A + "/profile")).StatusCode);
        Assert.Single(upstream.Requests.Where(x => x.Path.StartsWith("/api/public/tenant-sites/")));
        Assert.All(upstream.Requests.Where(x => x.Path.StartsWith("/api/public/tenant-sites/")), x => Assert.Empty(x.Authorization));
        await Task.Delay(1200);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/platform-tenant/api/tenants/" + A + "/profile")).StatusCode);
        Assert.Equal(2, upstream.Requests.Count(x => x.Path.StartsWith("/api/public/tenant-sites/")));
    }

    [Theory]
    [InlineData(200, 403)]
    [InlineData(404, 403)]
    [InlineData(503, 503)]
    public async Task Mismatch_unknown_site_and_lookup_failure_never_forward_protected_request(int lookupStatus, int expected)
    {
        await using var upstream = await Upstream(lookupStatus); await using var factory = Factory(upstream);
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Host = "alpha.localhost";
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(B));
        client.DefaultRequestHeaders.Add("X-Forwarded-Host", "localhost");
        using var response = await client.GetAsync("/platform-tenant/api/tenants/" + B + "/profile");
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Contains(expected == 403 ? "TENANT_HOST_MISMATCH" : "TENANT_SITE_LOOKUP_UNAVAILABLE", await response.Content.ReadAsStringAsync());
        Assert.All(upstream.Requests, x => Assert.StartsWith("/api/public/tenant-sites/", x.Path));
    }

    [Fact]
    public async Task Malformed_token_is_rejected_but_platform_context_has_no_tenant_constraint()
    {
        await using var upstream = await Upstream(); await using var factory = Factory(upstream);
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Host = "alpha.localhost";
        client.DefaultRequestHeaders.Authorization = new("Bearer", "malformed");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/iam/api/accounts/me")).StatusCode);
        Assert.Empty(upstream.Requests);
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(null));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/iam/api/accounts/me")).StatusCode);
        Assert.Equal(2, upstream.Requests.Count);
    }

    [Theory]
    [InlineData("/community-event/api/tenants/{A}/content/feed", 200)]
    [InlineData("/b2b-networking/api/companies/00000000-0000-0000-0000-000000000009/b2b/recommendations?tenantId={A}", 200)]
    [InlineData("/community-event/api/tenants/{B}/content/feed", 403)]
    [InlineData("/company-membership/api/association/tenants/{B}/memberships", 403)]
    [InlineData("/billing-payment/api/billing/invoices?tenantId={B}", 403)]
    [InlineData("/community-event/api/tenants/{A}/content/feed?tenantId={B}", 403)]
    public async Task Multi_association_sessions_may_only_address_the_host_association(string path, int expected)
    {
        // Business sessions carry no single association (IAM answers 204), so the token check alone cannot bind them.
        await using var upstream = await Upstream(); await using var factory = Factory(upstream);
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Host = "alpha.localhost";
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(null));
        using var response = await client.GetAsync(path.Replace("{A}", A.ToString()).Replace("{B}", B.ToString()));
        Assert.Equal(expected, (int)response.StatusCode);
        if (expected == 403)
        {
            Assert.Contains("TENANT_HOST_MISMATCH", await response.Content.ReadAsStringAsync());
            Assert.DoesNotContain(upstream.Requests, x => x.Path.Contains("/tenants/") || x.Path.Contains("/billing/"));
        }
    }

    [Fact]
    public async Task Multi_association_sessions_on_an_unknown_host_cannot_address_an_association()
    {
        await using var upstream = await Upstream(lookupStatus: 404); await using var factory = Factory(upstream);
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Host = "unknown.localhost";
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(null));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/community-event/api/tenants/{A}/content/feed")).StatusCode);
        // Without an association in the request, the platform/business context keeps its existing behaviour.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/iam/api/accounts/me")).StatusCode);
    }

    [Fact]
    public async Task Current_session_tokens_resolve_live_scope_and_do_not_cache_authorization()
    {
        await using var upstream = await Upstream(liveTenant: B); await using var factory = Factory(upstream);
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Host = "alpha.localhost";
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(null));
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/iam/api/accounts/me")).StatusCode);
        Assert.Equal(2, upstream.Requests.Count(x => x.Path == "/api/accounts/me/tenant-access"));
        Assert.Equal(0, upstream.Requests.Count(x => x.Path == "/api/accounts/me"));
    }
}
