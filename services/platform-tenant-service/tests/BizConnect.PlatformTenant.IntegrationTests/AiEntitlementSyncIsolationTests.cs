using BizConnect.PlatformTenant.Application.Tenants;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class AiEntitlementSyncIsolationTests
{
    private sealed class Source(Guid[] tenants, Guid broken) : IAiEntitlementSource
    {
        public bool FailEvaluation;
        public Task<IReadOnlyList<Guid>> PageAsync(Guid? afterTenant, int size, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Guid>>(tenants.Skip(afterTenant is null ? 0 : Array.IndexOf(tenants, afterTenant.Value) + 1).Take(size).ToArray());
        public Task<AiEntitlementSnapshot> EvaluateAsync(Guid tenantId, CancellationToken ct, string capabilityCode = AiEntitlementSync.FeatureCode)
        {
            if (FailEvaluation && tenantId == broken) throw new InvalidOperationException("Synthetic evaluation failure");
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new AiEntitlementSnapshot(tenantId, capabilityCode, false, now, now.AddMinutes(2), null, null, 1, now));
        }
    }
    private sealed class Client(Guid broken) : IAiEntitlementClient
    {
        public List<Guid> Sent { get; } = [];
        public bool FailDelivery = true;
        public bool Timeout;
        public Task SendAsync(AiEntitlementSnapshot snapshot, CancellationToken ct)
        {
            if (Timeout && snapshot.TenantId == broken) throw new TaskCanceledException("Synthetic HTTP timeout");
            if (FailDelivery && snapshot.TenantId == broken) throw new HttpRequestException("Synthetic delivery failure");
            Sent.Add(snapshot.TenantId);
            return Task.CompletedTask;
        }
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task FailedTenantDoesNotStarveLaterPagesAndIsRetriedOnNextCycle(bool evaluationFailure, bool timeout)
    {
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var source = new Source(ids, ids[0]) { FailEvaluation = evaluationFailure };
        var client = new Client(ids[0]) { FailDelivery = !evaluationFailure, Timeout = timeout };
        var sync = new AiEntitlementSync(source, client);
        var first = await sync.RunAsync(null, 2, 1, default);
        Assert.Equal(1, first.Sent); Assert.Equal(1, first.Failed); Assert.Equal(ids[1], first.NextTenant);
        var rest = await sync.RunAsync(first.NextTenant, 2, 1, default);
        Assert.Equal(1, rest.Sent); Assert.Null(rest.NextTenant);
        Assert.Equal(ids.Skip(1).SelectMany(id => Enumerable.Repeat(id, 3)), client.Sent);
        source.FailEvaluation = false; client.FailDelivery = false; client.Timeout = false; client.Sent.Clear();
        var retry = await sync.RunAsync(null, 2, 10, default);
        Assert.Equal(3, retry.Sent); Assert.Equal(0, retry.Failed); Assert.Equal(ids.SelectMany(id => Enumerable.Repeat(id, 3)), client.Sent);
    }
    [Fact]
    public async Task CancellationIsNotSwallowedAsTenantFailure()
    {
        var id = Guid.NewGuid(); var client = new Client(id);
        using var stop = new CancellationTokenSource(); stop.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => new AiEntitlementSync(new Source([id], id), client).RunAsync(null, 2, 1, stop.Token));
    }
}
