using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.Contracts.Insights.V1;
using BizConnect.InsightsAudit.API;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Reconciliation;

public sealed class AuditRefreshTests
{
    public class Store : DispatchProxy
    {
        public readonly ConcurrentDictionary<Guid, OwnerEvidence> Events = new();
        public readonly TaskCompletionSource MetricReached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource TenantCycleReached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == nameof(IReportingStore.IngestAsync))
            {
                var item = (OwnerEvidence)args![0]!;
                return Task.FromResult(Events.TryAdd(item.EventId, item));
            }
            throw new InvalidOperationException("Unexpected store call: " + method.Name);
        }
    }

    private sealed class Setup : IDisposable
    {
        public readonly string KeyPath = Path.GetTempFileName();
        public readonly IReportingStore Store = DispatchProxy.Create<IReportingStore, Store>();
        public readonly ConcurrentBag<(string Producer, Guid? Tenant)> Calls = [];
        public readonly HttpClient Http;
        public readonly IConfiguration Config;
        public readonly ServiceProvider Services;
        public readonly AuditRefresh Refresh;
        public readonly Guid LoginId = Guid.NewGuid();
        private readonly string occurredAt = DateTimeOffset.UtcNow.ToString("O");
        public bool RejectPlatform;
        public bool RejectMetrics;
        public bool ForeignScope;
        public Guid? DiscoveredTenant;

        public Setup(bool schedule = false, string? missingProducer = null)
        {
            using var rsa = RSA.Create(2048);
            File.WriteAllText(KeyPath, rsa.ExportPkcs8PrivateKeyPem());
            var values = new Dictionary<string, string?> {
                ["OwnerSync:Issuer"] = "tests", ["OwnerSync:KeyId"] = "tests", ["OwnerSync:PrivateKeyPath"] = KeyPath,
                ["OwnerSync:Schedule:Enabled"] = schedule.ToString(), ["OwnerSync:Schedule:LookbackDays"] = "1"
            };
            foreach (var producer in OwnerProjectionSync.Channels.Keys.Where(x => x != missingProducer))
            {
                values[$"OwnerSync:{producer}:BaseUrl"] = $"https://{producer}.local/";
                values[$"OwnerSync:{producer}:AllowedAuthority"] = $"{producer}.local";
            }
            Config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
            Http = new HttpClient(new Wire(request => {
                var producer = request.RequestUri!.Host[..^6];
                Assert.NotNull(request.Headers.Authorization);
                var token = request.Headers.Authorization!.Parameter!.Split('.')[1];
                token = token.Replace('-', '+').Replace('_', '/');
                using var claims = JsonDocument.Parse(Convert.FromBase64String(token.PadRight((token.Length + 3) / 4 * 4, '=')));
                var scope = claims.RootElement.GetProperty("tenant").GetString();
                Guid? tenant = scope == "PLATFORM" ? null : Guid.Parse(scope!);
                Assert.Equal(producer, claims.RootElement.GetProperty("aud").GetString());
                if (request.RequestUri.AbsolutePath.EndsWith("/GetDailySnapshots"))
                {
                    ((Store)Store).MetricReached.TrySetResult();
                    // Billing is the last snapshot producer; Platform intentionally has no snapshots.
                    if (producer == "billing-payment-service" && tenant is not null)
                        ((Store)Store).TenantCycleReached.TrySetResult();
                    return Task.FromResult(RejectMetrics ? Wire.Rpc(code: StatusCode.PermissionDenied)
                        : Wire.Rpc(new GetDailySnapshotsResponse()));
                }
                Assert.EndsWith("/GetEvidencePage", request.RequestUri.AbsolutePath);
                Calls.Add((producer, tenant));
                if (producer == "platform-tenant-service" && RejectPlatform)
                    return Task.FromResult(Wire.Rpc(code: StatusCode.PermissionDenied));
                var response = new GetEvidencePageResponse();
                if (producer == "platform-tenant-service" && DiscoveredTenant is { } discovered)
                    response.Items.Add(new OwnerEvidenceItem {
                        EventId = discovered.ToString(), Producer = producer,
                        EventType = "platform-tenant-service.tenant-history.v1", PayloadVersion = 1,
                        TenantId = discovered.ToString(), Category = "ADMIN", Action = "Tenant_PENDING_ACTIVATION",
                        ResourceType = "Tenant", Result = "SUCCESS", OccurredAt = occurredAt
                    });
                if (producer == "iam-service")
                    response.Items.Add(new OwnerEvidenceItem {
                        EventId = LoginId.ToString(), Producer = producer, EventType = "AccountLoggedIn", PayloadVersion = 1,
                        TenantId = (ForeignScope ? Guid.NewGuid() : tenant)?.ToString() ?? "",
                        Category = "SECURITY", Action = "AccountLoggedIn", ResourceType = "Account", Result = "SUCCESS",
                        OccurredAt = occurredAt
                    });
                return Task.FromResult(Wire.Rpc(response));
            }));
            Services = new ServiceCollection().AddScoped(_ => new OwnerProjectionSync(Http, Config, Store, TimeProvider.System))
                .BuildServiceProvider();
            Refresh = new(Services.GetRequiredService<IServiceScopeFactory>(), Config, TimeProvider.System, NullLogger<AuditRefresh>.Instance);
        }
        public void Dispose() { Refresh.Dispose(); Services.Dispose(); Http.Dispose(); File.Delete(KeyPath); }
    }

    [Fact]
    public async Task LatestIamLoginIsIngestedEvenWhenPlatformRejectsAndDoesNotClaimCompleteFreshness()
    {
        using var setup = new Setup { RejectPlatform = true };
        var result = await setup.Refresh.RefreshAsync(null, default);
        Assert.Equal("UNAVAILABLE", result.Status); Assert.Null(result.LastSynchronizedAt);
        Assert.Equal("AccountLoggedIn", ((Store)setup.Store).Events[setup.LoginId].Action);
        Assert.Equal(2, setup.Calls.Count);
    }

    [Fact]
    public async Task MissingIamConfigurationDoesNotSuppressPlatformOrAnnounceAllSourcesUpdated()
    {
        using var setup = new Setup(missingProducer: "iam-service");
        var result = await setup.Refresh.RefreshAsync(null, default);
        Assert.Equal("NOT_CONFIGURED", result.Status); Assert.Null(result.LastSynchronizedAt);
        Assert.Equal("platform-tenant-service", Assert.Single(setup.Calls).Producer);
    }

    [Fact]
    public async Task TenantReadsScanAllSixOwnersAndDoNotReuseAnotherScopesCachedResult()
    {
        using var setup = new Setup();
        var first = Guid.NewGuid(); var second = Guid.NewGuid();
        foreach (var tenant in new[] { first, second })
        {
            var result = await setup.Refresh.RefreshAsync(tenant, default);
            Assert.Equal("UPDATED", result.Status);
            var calls = setup.Calls.Where(x => x.Tenant == tenant).ToArray();
            Assert.Equal(8, calls.Length); // Community and B2B each expose two evidence channels.
            Assert.Equal(OwnerProjectionSync.Channels.Keys.Order(), calls.Select(x => x.Producer).Distinct().Order());
        }
        Assert.Equal(16, setup.Calls.Count);
        Assert.Equal("UPDATED", (await setup.Refresh.RefreshAsync(first, default)).Status);
        Assert.Equal(16, setup.Calls.Count);
    }

    [Fact]
    public async Task ForeignTenantEvidenceIsRejectedWithoutWritingAndOtherSourcesStillRefresh()
    {
        using var setup = new Setup { ForeignScope = true };
        var result = await setup.Refresh.RefreshAsync(Guid.NewGuid(), default);
        Assert.Equal("UNAVAILABLE", result.Status); Assert.Empty(((Store)setup.Store).Events);
        Assert.Equal(8, setup.Calls.Count);
    }

    [Fact]
    public async Task IamOperatorSyncIngestsAuditWithoutRequestingUnsupportedMetricSnapshots()
    {
        using var setup = new Setup { RejectMetrics = true };
        using var scope = setup.Services.CreateScope();
        var day = BizConnect.Time.VietnamTime.DayStart(DateTimeOffset.UtcNow);
        var result = await scope.ServiceProvider.GetRequiredService<OwnerProjectionSync>()
            .RunAsync("iam-service", null, day, day.AddDays(1), 1, default);
        Assert.Equal(0,result.Snapshots);Assert.Equal(1,result.Evidence);
        Assert.False(((Store)setup.Store).MetricReached.Task.IsCompleted);
        Assert.True(((Store)setup.Store).Events.ContainsKey(setup.LoginId));
    }

    [Fact]
    public async Task WorkerKeepsIamAuditWhenPlatformAndMetricEndpointsFail()
    {
        using var setup = new Setup(schedule: true) { RejectPlatform = true, RejectMetrics = true };
        var knownTenant = new ConfigurationBuilder().AddConfiguration(setup.Config)
            .AddInMemoryCollection(new Dictionary<string,string?> { ["OwnerSync:Schedule:TenantIds:0"] = Guid.NewGuid().ToString("D") }).Build();
        using var worker = new OwnerSyncWorker(setup.Services.GetRequiredService<IServiceScopeFactory>(),
            knownTenant, TimeProvider.System, NullLogger<OwnerSyncWorker>.Instance);
        await worker.StartAsync(default);
        try
        {
            await ((Store)setup.Store).MetricReached.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(((Store)setup.Store).Events.ContainsKey(setup.LoginId));
        }
        finally { await worker.StopAsync(default); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkerDiscoversNewTenantAndReconcilesEveryOwnerWithoutSeedTenantConfiguration(bool alreadyInInbox)
    {
        var tenant = Guid.NewGuid();
        using var setup = new Setup(schedule: true) { DiscoveredTenant = tenant };
        if (alreadyInInbox)
            ((Store)setup.Store).Events[tenant] = new(tenant, "platform-tenant-service", "platform-tenant-service.tenant-history.v1",
                1, tenant, "ADMIN", "Tenant_PENDING_ACTIVATION", "Tenant", null, "SUCCESS", null, null, DateTimeOffset.UtcNow);
        using var worker = new OwnerSyncWorker(setup.Services.GetRequiredService<IServiceScopeFactory>(),
            setup.Config, TimeProvider.System, NullLogger<OwnerSyncWorker>.Instance);
        await worker.StartAsync(default);
        try
        {
            await ((Store)setup.Store).TenantCycleReached.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Contains(setup.Calls, x => x.Producer == "platform-tenant-service" && x.Tenant is null);
            Assert.Equal(OwnerProjectionSync.Channels.Keys.Where(x => x != "platform-tenant-service").Order(),
                setup.Calls.Where(x => x.Tenant == tenant).Select(x => x.Producer).Distinct().Order());
        }
        finally { await worker.StopAsync(default); }
    }

    [Fact]
    public async Task RepeatedEvidenceRefreshReplaysExistingEventWithoutDuplicateLogin()
    {
        using var setup = new Setup();
        Assert.Equal("UPDATED", (await setup.Refresh.RefreshAsync(null, default)).Status);
        using var second = new AuditRefresh(setup.Services.GetRequiredService<IServiceScopeFactory>(),
            setup.Config, TimeProvider.System, NullLogger<AuditRefresh>.Instance);
        Assert.Equal("UPDATED", (await second.RefreshAsync(null, default)).Status);
        Assert.Equal(4, setup.Calls.Count);
        Assert.Single(((Store)setup.Store).Events);
    }
}
