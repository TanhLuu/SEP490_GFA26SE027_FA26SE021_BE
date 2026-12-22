using BizConnect.PlatformTenant.Application.Features.AiEntitlements;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeAiEntitlements : IAiEntitlementStore, IAiEntitlementSettings, IAiEntitlementClient, ITenantOperationsReader
{
    public Dictionary<Guid, FakeTenantStore> Tenants { get; } = new() { [TestData.TenantId] = new() };
    public int ValiditySeconds { get; set; } = 60;
    public long Revision { get; private set; }
    public List<(Guid Tenant, string Capability)> Fences { get; } = [];
    public List<AiEntitlementSnapshot> Sent { get; } = [];
    public List<AiEntitlementSnapshot> Attempts { get; } = [];
    public HashSet<Guid> FailedTenants { get; } = [];
    public Exception? Failure { get; set; }
    public Task<IReadOnlyList<Guid>> PageAsync(Guid? after, int size, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>(Tenants.Keys.Where(id => after is null || id.CompareTo(after.Value) > 0).Order().Take(size).ToArray());
    public Task<AssociationVerification?> OpenDossierAsync(Guid tenant, CancellationToken ct) => Task.FromResult<AssociationVerification?>(null);
    public Task<DateTimeOffset?> SuspendedAtAsync(Guid tenant, CancellationToken ct) => Task.FromResult<DateTimeOffset?>(null);
    public Task<TenantOperation?> OperationAsync(Guid tenant, CancellationToken ct) => Task.FromResult<TenantOperation?>(null);
    public Task<T> InLockAsync<T>(Guid tenant, Func<Task<T>> work, CancellationToken ct) => work();
    public Task<Tenant[]> LockedTenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Tenants.TryGetValue(tenant, out var state) && state.Row is not null ? new[] { state.Row } : []);
    public Task<TenantSubscription[]> LockedTermsAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Tenants[tenant].Row!.Subscriptions.ToArray());
    public Task FenceDefinitionsAsync(Guid tenant, string capability, CancellationToken ct) { Fences.Add((tenant, capability)); return Task.CompletedTask; }
    public Task<PlanVersion[]> LockedVersionsAsync(Guid version, CancellationToken ct) => Task.FromResult(Tenants.Values.SelectMany(t => t.Row!.Subscriptions).Where(t => t.PlanVersionId == version).Select(t => t.PlanVersion).Distinct().ToArray());
    public Task<PlanVersionQuota[]> QuotasAsync(Guid version, CancellationToken ct) => Task.FromResult(Tenants.Values.SelectMany(t => t.Row!.Subscriptions).Where(t => t.PlanVersionId == version).SelectMany(t => t.PlanVersion.Quotas).ToArray());
    public Task<long> NextRevisionAsync(CancellationToken ct) => Task.FromResult(++Revision);
    public Task<Tenant?> TenantAsync(Guid id, CancellationToken ct) => Task.FromResult(Tenants.TryGetValue(id, out var state) ? state.Row : null);
    public Task<TenantSubscription[]> SubscriptionsAsync(Guid id, CancellationToken ct) => LockedTermsAsync(id, ct);
    public Task<FeatureDefinition[]> FeaturesAsync(CancellationToken ct) => Task.FromResult(Tenants.Values.SelectMany(s => s.Features).DistinctBy(f => f.FeatureId).ToArray());
    public Task<Guid[]> PlanFeaturesAsync(Guid version, CancellationToken ct) => Task.FromResult(Tenants.Values.SelectMany(s => s.Row!.Subscriptions).Where(s => s.PlanVersionId == version).SelectMany(s => s.PlanVersion.Features).Select(f => f.FeatureId).ToArray());
    public Task<TenantSetting[]> PreferencesAsync(Guid tenant, CancellationToken ct) => Tenants[tenant].PreferencesAsync(tenant, ct);
    public Task<PlanVersionQuota[]> PlanQuotasAsync(Guid version, CancellationToken ct) => QuotasAsync(version, ct);
    public Task<Guid?> OwnerAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Tenants[tenant].Owner);
    public Task<AssociationVerification[]> OwnedSuspensionsAsync(Guid tenant, CancellationToken ct) => Tenants[tenant].OwnedSuspensionsAsync(tenant, ct);
    public Task<AssociationVerification[]> OpenRequestsAsync(Guid tenant, CancellationToken ct) => Tenants[tenant].OpenRequestsAsync(tenant, ct);
    public Task SendAsync(AiEntitlementSnapshot snapshot, CancellationToken ct)
    {
        Attempts.Add(snapshot);
        if (Failure is not null) throw Failure;
        if (FailedTenants.Contains(snapshot.TenantId)) throw new HttpRequestException("AI offline for tenant");
        Sent.Add(snapshot);
        return Task.CompletedTask;
    }
}
