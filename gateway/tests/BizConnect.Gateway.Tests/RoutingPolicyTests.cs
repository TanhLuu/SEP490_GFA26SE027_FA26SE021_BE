using System.Text.Json;
using BizConnect.Gateway.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.Gateway.Tests;

[Trait("Category", "Unit")]
public sealed class RoutingPolicyTests
{
    [Fact]
    public void Private_rpc_method_addresses_are_blocked_in_every_public_family()
    {
        foreach(var service in new[]{"iam","platform","company","community","b2b","billing","notification","insights","ai"})
            Assert.True(PublicInternalApiBoundary.IsBlocked(new PathString("/"+service+"/bizconnect."+service+".v1.InternalService/Invoke")));
        Assert.False(PublicInternalApiBoundary.IsBlocked(new PathString("/iam/api/auth/login")));
    }
    [Fact]
    public void TrafficPolicy_DefaultsInactive_AndRejectsInvalidEnabledConfiguration()
    {
        static GatewayTrafficPolicy Create(Dictionary<string, string?> values) =>
            GatewayTrafficPolicy.Create(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        var defaults = Create([]);
        Assert.False(defaults.RateLimitingEnabled);
        Assert.Null(defaults.PermitLimit);
        Assert.Null(defaults.WindowSeconds);
        Assert.Null(defaults.DownstreamTimeoutSeconds);
        Dictionary<string, string?>[] invalid =
        [
            new() { ["RateLimiting:Enabled"] = "true" },
            new() { ["RateLimiting:Enabled"] = "true", ["RateLimiting:PermitLimit"] = "2" },
            new() { ["RateLimiting:PermitLimit"] = "0" },
            new() { ["RateLimiting:WindowSeconds"] = "-1" },
            new() { ["RateLimiting:WindowSeconds"] = int.MaxValue.ToString() },
            new() { ["DownstreamTimeout:Enabled"] = "true" },
            new() { ["DownstreamTimeout:Seconds"] = "0" },
            new() { ["DownstreamTimeout:Seconds"] = int.MaxValue.ToString() }
        ];
        foreach (var values in invalid) Assert.Throws<InvalidOperationException>(() => Create(values));
        // These numbers are test-only, never production defaults.
        var enabled = Create(new()
        {
            ["RateLimiting:Enabled"] = "true", ["RateLimiting:PermitLimit"] = "2",
            ["RateLimiting:WindowSeconds"] = "60", ["DownstreamTimeout:Enabled"] = "true",
            ["DownstreamTimeout:Seconds"] = "1", ["Routes:0:UpstreamPathTemplate"] = "/iam/{everything}"
        });
        Assert.True(enabled.RateLimitingEnabled);
        Assert.Equal(1, enabled.DownstreamTimeoutSeconds);
        Assert.True(enabled.IsProxyRequest(new PathString("/IAM/api/test-only")));
        Assert.False(enabled.IsProxyRequest(new PathString("/iam-other/api/test-only")));
        Assert.False(enabled.IsProxyRequest(new PathString("/health")));
        Assert.Null(Create(new() { ["DownstreamTimeout:Seconds"] = "1" }).DownstreamTimeoutSeconds);
        using var settings = JsonDocument.Parse(RepositoryFiles.Read("gateway/src/BizConnect.Gateway/appsettings.json"));
        Assert.False(settings.RootElement.GetProperty("RateLimiting").GetProperty("Enabled").GetBoolean());
        Assert.False(settings.RootElement.GetProperty("DownstreamTimeout").GetProperty("Enabled").GetBoolean());
        Assert.False(settings.RootElement.GetProperty("RateLimiting").TryGetProperty("PermitLimit", out _));
        Assert.False(settings.RootElement.GetProperty("DownstreamTimeout").TryGetProperty("Seconds", out _));
    }

    [Fact]
    public void LocalRoutes_MatchServiceEvidence_AndAiRemainsInternal()
    {
        using var json = JsonDocument.Parse(RepositoryFiles.Read("gateway/src/BizConnect.Gateway/ocelot.Development.json"));
        var routes = json.RootElement.GetProperty("Routes").EnumerateArray().ToArray();
        string[] prefixes = ["iam", "platform-tenant", "company-membership", "community-event",
            "b2b-networking", "billing-payment", "notification", "insights-audit"];
        int[] ports = [5100, 5200, 5300, 5400, 5500, 5600, 5700, 5800];
        Assert.Equal(prefixes.Length, routes.Length);
        Assert.Equal(routes.Length, routes.Select(r => r.GetProperty("UpstreamPathTemplate").GetString())
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        for (var i = 0; i < routes.Length; i++)
        {
            Assert.Equal($"/{prefixes[i]}/{{everything}}", routes[i].GetProperty("UpstreamPathTemplate").GetString());
            Assert.Equal("/{everything}", routes[i].GetProperty("DownstreamPathTemplate").GetString());
            Assert.Equal("https", routes[i].GetProperty("DownstreamScheme").GetString());
            var address = routes[i].GetProperty("DownstreamHostAndPorts")[0];
            Assert.Equal("localhost", address.GetProperty("Host").GetString());
            Assert.Equal(ports[i], address.GetProperty("Port").GetInt32());
            var projects = new[] { "IAM", "PlatformTenant", "CompanyMembership", "CommunityEvent",
                "B2BNetworking", "BillingPayment", "Notification", "InsightsAudit" };
            using var serviceLaunch = JsonDocument.Parse(RepositoryFiles.Read(
                $"services/{prefixes[i]}-service/src/BizConnect.{projects[i]}.API/Properties/launchSettings.json"));
            Assert.Equal($"https://localhost:{ports[i]};http://localhost:{ports[i] + 1}",
                serviceLaunch.RootElement.GetProperty("profiles").GetProperty("https").GetProperty("applicationUrl").GetString());
        }
        Assert.Contains("/internal/ai", RepositoryFiles.Read("services/ai-service/app/api/routes/integration.py"));
        Assert.DoesNotContain(routes, r => r.GetProperty("UpstreamPathTemplate").GetString()!.StartsWith("/ai/"));
        using var launch = JsonDocument.Parse(RepositoryFiles.Read("gateway/src/BizConnect.Gateway/Properties/launchSettings.json"));
        Assert.Equal("https://localhost:5000;http://localhost:5001", launch.RootElement.GetProperty("profiles").GetProperty("https")
            .GetProperty("applicationUrl").GetString());
    }

    [Fact]
    public void DockerRoutes_UseExistingServiceDnsHttp8080_AndHostMappings()
    {
        var compose = RepositoryFiles.Read("deploy/docker-compose.yml");
        string[] services = ["iam-service", "platform-tenant-service", "company-membership-service",
            "community-event-service", "b2b-networking-service", "billing-payment-service", "notification-service", "insights-audit-service"];
        using var defaults = JsonDocument.Parse(RepositoryFiles.Read("gateway/src/BizConnect.Gateway/ocelot.json"));
        var routes = defaults.RootElement.GetProperty("Routes").EnumerateArray().ToArray();
        for (var i = 0; i < services.Length; i++)
        {
            Assert.Equal("http", routes[i].GetProperty("DownstreamScheme").GetString());
            Assert.Equal(services[i], routes[i].GetProperty("DownstreamHostAndPorts")[0].GetProperty("Host").GetString());
            Assert.Equal(8080, routes[i].GetProperty("DownstreamHostAndPorts")[0].GetProperty("Port").GetInt32());
            Assert.Contains($"  {services[i]}:", compose);
            Assert.Contains($"Routes__{i}__DownstreamHostAndPorts__0__Host: {services[i]}", compose);
            Assert.Contains($"Routes__{i}__DownstreamScheme: http", compose);
            Assert.Contains($"Routes__{i}__DownstreamHostAndPorts__0__Port: \"8080\"", compose);
            Assert.Contains("ENV ASPNETCORE_HTTP_PORTS=8080", RepositoryFiles.Read($"services/{services[i]}/Dockerfile"));
        }
        Assert.Contains("\"5001:8080\"", compose);
        Assert.Contains("\"5701:8080\"", compose);
        Assert.DoesNotContain("  ai-service:", compose);
        Assert.Contains("ENV ASPNETCORE_HTTP_PORTS=8080", RepositoryFiles.Read("gateway/src/BizConnect.Gateway/Dockerfile"));
    }

    [Fact]
    public void InternalBoundary_BlocksEquivalentNotificationPaths_WithoutBlockingPublicPaths()
    {
        string[] blocked = ["/iam/api/internal/platform-tenant/access", "/billing-payment/api/internal/billing/platform-subscription-invoices", "/platform-tenant/api/internal/test", "/company-membership/api/internal/test", "/ai/internal/ai/test", "/notification/api/internal", "/NOTIFICATION/API/INTERNAL/email-deliveries",
            "/notification/api/internal/", "/notification/api%2Finternal/email-deliveries",
            "/notification//api/internal/email-deliveries", "/notification/api/./internal/email-deliveries",
            "/notification/api/admin/../internal/email-deliveries", "/notification/api%5Cinternal/email-deliveries"];
        foreach (var path in blocked) Assert.True(PublicInternalApiBoundary.IsBlocked(new PathString(path)), path);
        string[] allowed = ["/notification/api/admin/email-configuration", "/notification/api/internalized",
            "/notification/health", "/iam/api/auth/login", "/health", "/unknown"];
        foreach (var path in allowed) Assert.False(PublicInternalApiBoundary.IsBlocked(new PathString(path)), path);
    }

    [Fact]
    public void CorsPolicy_DefaultsDenyOrigins_AndRejectsUnsafeConfiguration()
    {
        var empty = GatewayCorsPolicy.Create(new ConfigurationBuilder().Build());
        Assert.Empty(empty.Origins);
        Assert.False(empty.AllowAnyOrigin);
        Assert.False(empty.SupportsCredentials);
        string[] invalid = ["*", "https://*.example", "null", "https://client.example/",
            "https://client.example/path", "https://client.example?query=one", "https://client.example#fragment",
            "https://user:fake@client.example", "ftp://client.example", ""];
        foreach (var origin in invalid)
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["Cors:AllowedOrigins:0"] = origin }).Build();
            Assert.Throws<InvalidOperationException>(() => GatewayCorsPolicy.Create(config));
        }
        var valid = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Cors:AllowedOrigins:0"] = "https://client.example" }).Build();
        var policy = GatewayCorsPolicy.Create(valid);
        Assert.Equal("https://client.example", Assert.Single(policy.Origins));
        Assert.False(policy.SupportsCredentials);
        Assert.Equal(new[] { "GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS" }, policy.Methods);
        Assert.Equal(new[] { "Authorization", "Content-Type", "Accept", "X-Correlation-ID", "Idempotency-Key" }, policy.Headers);
        Assert.Empty(policy.ExposedHeaders);
    }
}
