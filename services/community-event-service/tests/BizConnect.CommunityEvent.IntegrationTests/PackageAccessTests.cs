using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using Xunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BizConnect.CommunityEvent.IntegrationTests;

internal sealed class ControlledCommunityPackages : ICommunityPackagePolicy
{
    public HashSet<string> Disabled { get; } = [];
    public bool Unavailable { get; set; }
    public List<(Guid Tenant, string Code)> Calls { get; } = [];
    public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => Unavailable ? throw new ExternalDependencyUnavailableException() : Task.CompletedTask;
    public Task RequireAsync(Guid tenant, string code, CancellationToken ct)
    {
        Calls.Add((tenant, code));
        if (Unavailable) throw new ExternalDependencyUnavailableException();
        if (Disabled.Contains(code)) throw new ForbiddenException();
        return Task.CompletedTask;
    }
}

public sealed class PackageAccessTests
{
    [Fact]
    public async Task RealGroupClient_RejectsWrongTenantExpiredDisabledAndUnavailablePolicy()
    {
        using var rsa = RSA.Create(2048); await using var host = new ContentTestHost();
        var upstream = new GroupResponse(host.Tenant);
        host.IntegrationConfigure = b => {
            b.UseSetting("PlatformCapabilities:BaseUrl", "https://platform.test/"); b.UseSetting("PlatformCapabilities:AllowedAuthority", "platform.test");
            b.UseSetting("CommunityLookupServiceAuthentication:Issuer", "group-tests"); b.UseSetting("CommunityLookupServiceAuthentication:KeyId", "group-tests");
            b.UseSetting("CommunityLookupServiceAuthentication:PrivateKeyPem", rsa.ExportPkcs8PrivateKeyPem());
            b.ConfigureServices(s => {
                s.RemoveAll<ICommunityPackagePolicy>(); s.AddScoped<ICommunityPackagePolicy, PlatformPackagePolicy>();
                s.AddHttpClient<CommunityPrivateClient>().ConfigurePrimaryHttpMessageHandler(() => upstream);
            });
        };
        // Survey historical reads deliberately bypass the optional package gate; exercise the live events gate.
        using var client = await host.InitializeAsync(); var route = $"/api/tenants/{host.Tenant}/events";
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(route)).StatusCode);
        foreach (var mode in new[] { "foreign", "expired", "outage" })
        {
            upstream.Mode = mode;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(route)).StatusCode);
        }
        upstream.Mode = "disabled";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(route)).StatusCode);
    }

    private sealed class GroupResponse(Guid tenant) : HttpMessageHandler
    {
        public string Mode { get; set; } = "valid";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal($"/api/internal/package-capabilities/tenants/{tenant:D}/EVENT_CREATION", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            if (Mode == "outage") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                tenantId = Mode == "foreign" ? Guid.NewGuid() : tenant, code = "EVENT_CREATION", isEnabled = Mode != "disabled",
                evaluatedAt = now.AddSeconds(-1), validUntil = Mode == "expired" ? now.AddMilliseconds(-500) : now.AddSeconds(5)
            }) });
        }
    }

    [Fact]
    public async Task SurveyAdministrationKeepsHistoricalReadAccessWhenPackageIsDisabled()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var events = $"/api/tenants/{host.Tenant}/events";
        var surveys = $"/api/tenants/{host.Tenant}/surveys";
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(events)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(surveys)).StatusCode);
        host.Packages.Disabled.Add("EVENT_CREATION");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(events)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(events + $"/{Guid.NewGuid()}/attendance")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(surveys)).StatusCode);
        host.Packages.Disabled.Add("SURVEYS");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(surveys)).StatusCode);
        host.Packages.Disabled.Clear(); host.Packages.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(events)).StatusCode);
        Assert.All(host.Packages.Calls, c => Assert.Equal(host.Tenant, c.Tenant));
    }
}
