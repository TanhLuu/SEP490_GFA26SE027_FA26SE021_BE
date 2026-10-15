using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class PlatformPackagePolicyTests
{
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 10, 15, 10, 0, 0, TimeSpan.Zero);
    }
    private sealed record Actor(Guid? AccountId, Guid? TenantId, string? Role, IReadOnlySet<string> Permissions) : ICurrentActor;
    private sealed class Replies(Guid tenant, TimeProvider clock, bool aiEnabled, string? malformed) : HttpMessageHandler
    {
        public List<string> Codes { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var prefix = $"/api/internal/package-capabilities/tenants/{tenant:D}/";
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.StartsWith(prefix, request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            var code = request.RequestUri.AbsolutePath[prefix.Length..]; Codes.Add(code);
            var at = clock.GetUtcNow();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    tenantId = malformed == "tenant" ? Guid.NewGuid() : tenant,
                    code = malformed == "code" ? "REPORT_EXPORT" : code,
                    isEnabled = code != "AI_ACCESS" || aiEnabled,
                    evaluatedAt = at,
                    validUntil = malformed == "expired" ? at : at.AddSeconds(10)
                })
            });
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string keyPath = Path.Combine(Path.GetTempPath(), "insights-package-test-" + Guid.NewGuid().ToString("N") + ".pem");
        private readonly HttpClient http;
        public readonly Guid Tenant = Guid.NewGuid();
        public Replies Replies { get; }
        public PlatformPackagePolicy Policy { get; }
        public Fixture(bool aiEnabled = true, string? malformed = null)
        {
            using var rsa = RSA.Create(2048);
            File.WriteAllText(keyPath, rsa.ExportPkcs8PrivateKeyPem());
            var clock = new Clock(); Replies = new(Tenant, clock, aiEnabled, malformed); http = new(Replies);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OwnerSync:Issuer"] = "package-tests", ["OwnerSync:KeyId"] = "package-tests",
                ["OwnerSync:PrivateKeyPath"] = keyPath,
                ["OwnerSync:platform-tenant-service:BaseUrl"] = "https://platform.invalid/",
                ["OwnerSync:platform-tenant-service:AllowedAuthority"] = "platform.invalid"
            }).Build();
            Policy = new(new OwnerProjectionSync(http, config, null!, clock), http, clock);
        }
        public void Dispose() { http.Dispose(); File.Delete(keyPath); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WorkerChecksRealAdapterForBothCapabilitiesBeforeDelivery(bool aiEnabled)
    {
        using var f = new Fixture(aiEnabled);
        var store = new EngagementNarrativeJobTests.Jobs();
        var narrative = new EngagementNarrativeJobTests.Narrative();
        var worker = new EngagementNarrativeJobRunner(store, f.Policy, narrative);
        await worker.RunAsync(new() { JobId = Guid.NewGuid(), TenantId = f.Tenant, CompanyId = Guid.NewGuid() }, Guid.NewGuid(), default);
        Assert.Equal(aiEnabled ? 1 : 0, narrative.Executions);
        Assert.Equal(aiEnabled ? null : "PACKAGE_CAPABILITY_DISABLED", store.Error);
        Assert.Equal(new[] { "ADVANCED_ANALYTICS", "AI_ACCESS" }, f.Replies.Codes);
    }

    [Theory]
    [InlineData("tenant")]
    [InlineData("code")]
    [InlineData("expired")]
    public async Task InvalidAiCapabilityResponsesNeverGrantAccess(string malformed)
    {
        using var f = new Fixture(malformed: malformed);
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => f.Policy.RequireAsync(f.Tenant, "AI_ACCESS", default));
        Assert.Equal(503, error.Status); Assert.Equal("PLATFORM_CAPABILITY_INVALID", error.Code);
    }

    [Fact]
    public async Task UnsupportedCodeIsRejectedBeforeNetwork()
    {
        using var f = new Fixture();
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => f.Policy.RequireAsync(f.Tenant, "UNSUPPORTED_CAPABILITY", default));
        Assert.Equal("INVALID_CAPABILITY", error.Code); Assert.Empty(f.Replies.Codes);
    }
}
