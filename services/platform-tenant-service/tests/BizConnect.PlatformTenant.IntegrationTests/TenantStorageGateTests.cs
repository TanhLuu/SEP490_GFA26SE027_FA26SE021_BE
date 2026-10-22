using System.Net;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class TenantStorageGateTests
{
    private sealed class Reached : Exception;

    private sealed class Activation : ITenantActivationRepository
    {
        public int Completions { get; private set; }
        public Task<VerifiedPaymentPersistenceResult> ProcessVerifiedPaymentAsync(PlatformSubscriptionPaymentVerified payment,
            string serializedPayload, DateTimeOffset receivedAt, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<TenantActivationPersistenceResult> CompleteProvisioningAsync(Guid tenantId, DateTimeOffset completedAt, CancellationToken cancellationToken)
        {
            Completions++;
            throw new Reached();
        }
    }

    private sealed class Storage(bool ready) : ITenantStorageProvisioner
    {
        public List<Guid> Calls { get; } = [];
        public Task EnsureReadyAsync(Guid tenantId, CancellationToken cancellationToken)
        {
            Calls.Add(tenantId);
            return ready ? Task.CompletedTask : throw new HttpRequestException("Community storage is not ready.");
        }
        public Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenantId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantStorageServiceStatus>>([]);
    }

    [Fact]
    public async Task Association_is_not_activated_while_its_storage_is_not_ready()
    {
        var activation = new Activation();
        var storage = new Storage(ready: false);
        var tenant = Guid.NewGuid();
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            new TenantProvisioningService(activation, storage, TimeProvider.System).CompleteAsync(tenant, default));
        Assert.Equal([tenant], storage.Calls);
        Assert.Equal(0, activation.Completions);
    }

    [Fact]
    public async Task Association_is_activated_after_its_storage_is_ready()
    {
        var activation = new Activation();
        var storage = new Storage(ready: true);
        await Assert.ThrowsAsync<Reached>(() =>
            new TenantProvisioningService(activation, storage, TimeProvider.System).CompleteAsync(Guid.NewGuid(), default));
        Assert.Equal(1, activation.Completions);
    }

    [Fact]
    public async Task Service_storage_is_not_contacted_unless_enabled()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([]).Build();
        using var http = new HttpClient(new Unreachable());
        await new ServiceTenantStorage(new PlatformMachineClient(http, configuration), configuration).EnsureReadyAsync(Guid.NewGuid(), default);
    }

    [Theory]
    [InlineData("Ai", "http://localhost:5901/", true, "Development", true)]
    [InlineData("Ai", "http://localhost:5901/", false, "Development", false)]
    [InlineData("Ai", "http://localhost:5901/", true, "Production", false)]
    [InlineData("Ai", "http://ai.example.test/", true, "Development", false)]
    [InlineData("Community", "http://localhost:5400/", true, "Development", false)]
    [InlineData("Community", "https://localhost:5400/", false, "Production", true)]
    public void Plain_http_is_accepted_only_for_the_local_ai_service(string destination, string url, bool allowLocal, string environment, bool accepted)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"PlatformIntegration:{destination}BaseUrl"] = url,
            ["AiEntitlement:AllowLocalHttp"] = allowLocal.ToString(),
            ["ASPNETCORE_ENVIRONMENT"] = environment
        }).Build();
        using var http = new HttpClient(new Unreachable());
        var client = new PlatformMachineClient(http, configuration);
        if (accepted) Assert.Equal(new Uri(url), client.GetEndpoint(destination));
        else Assert.Throws<HttpRequestException>(() => client.GetEndpoint(destination));
    }

    private sealed class StorageServices : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Url)> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.Method, request.RequestUri!.ToString()));
            var (status, body) = request.RequestUri!.Port switch
            {
                5400 => (HttpStatusCode.OK, """{"tenantId":"x","status":"READY","schemaVersion":17,"latestVersion":17,"failureCode":null,"updatedAt":"2026-10-22T01:00:00+00:00"}"""),
                5300 => (HttpStatusCode.ServiceUnavailable, "{}"),
                _ => (HttpStatusCode.OK, """{"tenant_id":"x","status":"MISSING","schema_version":null,"latest_version":"a1c0de5e0001","failure_code":null,"updated_at":null}""")
            };
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") });
        }
    }

    [Fact]
    public async Task Storage_status_reports_each_service_without_provisioning()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var keyPath = Path.Combine(Path.GetTempPath(), $"storage-status-{Guid.NewGuid():N}.pem");
        await File.WriteAllTextAsync(keyPath, rsa.ExportRSAPrivateKeyPem());
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PlatformServiceCredentials:Issuer"] = "platform-test", ["PlatformServiceCredentials:KeyId"] = "platform-test",
                ["PlatformServiceCredentials:PrivateKeyPath"] = keyPath,
                ["PlatformIntegration:CommunityBaseUrl"] = "https://localhost:5400/", ["PlatformIntegration:CommunityStorage:Enabled"] = "true",
                ["PlatformIntegration:CompanyBaseUrl"] = "https://localhost:5300/", ["PlatformIntegration:CompanyStorage:Enabled"] = "true",
                ["PlatformIntegration:AiBaseUrl"] = "https://localhost:5901/", ["PlatformIntegration:AiStorage:Enabled"] = "true"
            }).Build();
            var services = new StorageServices();
            using var http = new HttpClient(services);
            var states = await new ServiceTenantStorage(new PlatformMachineClient(http, configuration), configuration).StatusAsync(Guid.NewGuid(), default);
            Assert.Equal(
                [("Community", "READY", "17", (string?)null), ("Company", "UNREACHABLE", null, "HTTP_503"), ("Ai", "MISSING", null, null), ("Notification", "DISABLED", null, null)],
                states.Select(s => (s.Service, s.Status, s.SchemaVersion, s.FailureCode)).ToArray());
            Assert.Equal("a1c0de5e0001", states[2].LatestVersion);
            Assert.NotNull(states[0].UpdatedAt);
            // Reading never provisions: only GET requests, and none to a disabled service.
            Assert.All(services.Requests, r => Assert.Equal(HttpMethod.Get, r.Method));
            Assert.Equal(3, services.Requests.Count);
        }
        finally { File.Delete(keyPath); }
    }

    private sealed class Unreachable : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Community must not be called while storage provisioning is disabled.");
    }
}
