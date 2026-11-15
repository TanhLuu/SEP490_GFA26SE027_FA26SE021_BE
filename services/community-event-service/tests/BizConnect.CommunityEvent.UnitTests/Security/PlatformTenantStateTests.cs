using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Infrastructure.External;
using BizConnect.CommunityEvent.UnitTests.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Security;

public sealed class PlatformTenantStateTests
{
    [Fact]
    public async Task Anonymous_lookup_is_signed_and_request_scoped_even_without_a_subscription()
    {
        using var fixture = new Fixture("ACTIVE", operational: false);
        Assert.Equal("ACTIVE", await fixture.Policy.TenantStatusAsync(TestData.Tenant, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => fixture.Policy.RequireOperationalAsync(TestData.Tenant, default));
        Assert.Equal(1, fixture.Requests);
        Assert.Equal($"/api/internal/community/tenants/{TestData.Tenant:D}/operational", fixture.Path);
        Assert.Equal("Bearer", fixture.Scheme);
        Assert.False(string.IsNullOrEmpty(fixture.Token));
    }

    [Fact]
    public async Task Suspended_tenant_returns_the_specific_denial_for_writes()
    {
        using var fixture = new Fixture("SUSPENDED");
        var denied = await Assert.ThrowsAsync<ForbiddenException>(() => fixture.Policy.RequireOperationalAsync(TestData.Tenant, default));
        Assert.Equal("TENANT_NOT_ACTIVE", denied.Code);
    }

    [Theory]
    [InlineData("ACTIVE", true, false)]
    [InlineData("ACTIVE", false, true)]
    [InlineData("UNKNOWN", false, false)]
    [InlineData(null, false, false)]
    public async Task Expired_cross_tenant_or_unknown_state_fails_closed(string? status, bool expired, bool otherTenant)
    {
        using var fixture = new Fixture(status, expired: expired, otherTenant: otherTenant);
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => fixture.Policy.TenantStatusAsync(TestData.Tenant, default));
    }

    private sealed class Fixture : HttpMessageHandler
    {
        private readonly RSA key = RSA.Create(2048);
        private readonly HttpClient http;
        private readonly string? status;
        private readonly bool operational, expired, otherTenant;
        private readonly DateTimeOffset now = DateTimeOffset.UtcNow;
        public int Requests { get; private set; }
        public string? Path { get; private set; }
        public string? Scheme { get; private set; }
        public string? Token { get; private set; }
        public PlatformPackagePolicy Policy { get; }

        public Fixture(string? status, bool operational = true, bool expired = false, bool otherTenant = false)
        {
            this.status = status; this.operational = operational; this.expired = expired; this.otherTenant = otherTenant;
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PlatformCapabilities:BaseUrl"] = "https://platform.test/",
                ["PlatformCapabilities:AllowedAuthority"] = "platform.test",
                ["CommunityLookupServiceAuthentication:Issuer"] = "community-test",
                ["CommunityLookupServiceAuthentication:KeyId"] = "test-key",
                ["CommunityLookupServiceAuthentication:PrivateKeyPem"] = key.ExportPkcs8PrivateKeyPem()
            }).Build();
            http = new HttpClient(this, disposeHandler: false);
            var client = new CommunityPrivateClient(http, new HttpContextAccessor { HttpContext = new DefaultHttpContext() }, config, new Environment(), new TestActor { IsAuthenticated = false, AccountId = null, TenantId = null }, TimeProvider.System);
            Policy = new PlatformPackagePolicy(client, TimeProvider.System);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++; Path = request.RequestUri!.AbsolutePath; Scheme = request.Headers.Authorization?.Scheme; Token = request.Headers.Authorization?.Parameter;
            var at = expired ? now.AddMinutes(-1) : now;
            var json = JsonSerializer.Serialize(new { tenantId = otherTenant ? Guid.NewGuid() : TestData.Tenant, tenantStatus = status, operational, evaluatedAt = at, validUntil = at.AddSeconds(10) });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") });
        }

        protected override void Dispose(bool disposing) { if (disposing) { http.Dispose(); key.Dispose(); } base.Dispose(disposing); }
    }

    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
