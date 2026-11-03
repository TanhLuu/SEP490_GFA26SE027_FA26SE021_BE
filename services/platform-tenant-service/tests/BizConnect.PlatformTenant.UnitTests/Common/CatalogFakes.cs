using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeCatalog : IPlanCatalogStore, IFeatureCatalogStore, IQuotaCatalogStore, ICatalogWriteStore
{
    public List<PlatformPlan> Plans { get; } = [TestData.Version().Plan];
    public List<FeatureDefinition> Features { get; } = ImplementedCatalog.Definition.Features.Select(f => FeatureDefinitionRules.Create(f.Code, f.Name, f.Description, CatalogStatus.ACTIVE)).ToList();
    public List<QuotaDefinition> Quotas { get; } = ImplementedCatalog.Definition.Quotas.Select(q => QuotaDefinitionRules.Create(q.Code, q.Name, q.Unit, q.Description)).ToList();
    public List<object> Added { get; } = [];
    public List<object> Removed { get; } = [];
    public int Saves { get; private set; }
    public int Reads { get; private set; }
    public List<PlanVersion> Versions => Plans.SelectMany(p => p.Versions).ToList();
    public Task<PlatformPlan?> GetPlanWithVersionsAsync(Guid id, CancellationToken ct) { Reads++; return Task.FromResult(Plans.SingleOrDefault(p => p.PlanId == id)); }
    public Task<IReadOnlyList<PlatformPlan>> GetActivePlansWithVersionsAsync(CancellationToken ct) { Reads++; return Task.FromResult<IReadOnlyList<PlatformPlan>>(Plans.Where(p => p.Status == CatalogStatus.ACTIVE).ToArray()); }
    public Task<PlatformPlan?> GetActivePlanWithVersionsAsync(Guid id, CancellationToken ct) { Reads++; return Task.FromResult(Plans.SingleOrDefault(p => p.PlanId == id && p.Status == CatalogStatus.ACTIVE)); }
    public Task<PlatformPlan?> GetPlanForUpdateAsync(Guid id, CancellationToken ct) => GetPlanWithVersionsAsync(id, ct);
    public Task<IReadOnlyList<PlatformPlan>> GetPlansAsync(CatalogStatus? status, CancellationToken ct) { Reads++; return Task.FromResult<IReadOnlyList<PlatformPlan>>(Plans.Where(p => status is null || p.Status == status).ToArray()); }
    public Task<bool> PlanCodeExistsAsync(string code, CancellationToken ct) => Task.FromResult(Plans.Any(p => p.Code == code));
    public Task<PlanVersion?> GetPlanVersionWithDetailsAsync(Guid id, CancellationToken ct) => Task.FromResult(Versions.SingleOrDefault(v => v.PlanVersionId == id));
    public Task<IReadOnlyList<PlanVersion>> VersionsAsync(Guid id, bool details, CancellationToken ct) => Task.FromResult<IReadOnlyList<PlanVersion>>(Versions.Where(v => v.PlanId == id).ToArray());
    public Task<IReadOnlyList<FeatureDefinition>> GetFeaturesAsync(CatalogStatus? status, CancellationToken ct) { Reads++; return Task.FromResult<IReadOnlyList<FeatureDefinition>>(Features.Where(f => status is null || f.Status == status).ToArray()); }
    public Task<FeatureDefinition?> GetFeatureForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult(Features.SingleOrDefault(f => f.FeatureId == id));
    public Task<IReadOnlyList<FeatureDefinition>> GetFeaturesByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => Task.FromResult<IReadOnlyList<FeatureDefinition>>(Features.Where(f => ids.Contains(f.FeatureId)).ToArray());
    public Task<bool> FeatureCodeExistsAsync(string code, CancellationToken ct) => Task.FromResult(Features.Any(f => f.Code == code));
    public Task<IReadOnlyList<QuotaDefinition>> GetQuotasAsync(CancellationToken ct) { Reads++; return Task.FromResult<IReadOnlyList<QuotaDefinition>>(Quotas.ToArray()); }
    public Task<QuotaDefinition?> GetQuotaForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult(Quotas.SingleOrDefault(q => q.QuotaId == id));
    public Task<IReadOnlyList<QuotaDefinition>> GetQuotasByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => Task.FromResult<IReadOnlyList<QuotaDefinition>>(Quotas.Where(q => ids.Contains(q.QuotaId)).ToArray());
    public Task<bool> QuotaCodeExistsAsync(string code, CancellationToken ct) => Task.FromResult(Quotas.Any(q => q.Code == code));
    Task<bool> IFeatureCatalogStore.ReferencedAsync(Guid id, CancellationToken ct) => Task.FromResult(Versions.Any(v => v.Features.Any(f => f.FeatureId == id)));
    Task<bool> IQuotaCatalogStore.ReferencedAsync(Guid id, CancellationToken ct) => Task.FromResult(Versions.Any(v => v.Quotas.Any(q => q.QuotaId == id)));
    public Task AddPlanAsync(PlatformPlan row, CancellationToken ct) { Add(row); Saves++; return Task.CompletedTask; }
    public Task AddFeatureAsync(FeatureDefinition row, CancellationToken ct) { Add(row); Saves++; return Task.CompletedTask; }
    public Task AddQuotaAsync(QuotaDefinition row, CancellationToken ct) { Add(row); Saves++; return Task.CompletedTask; }
    public Task SaveChangesAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
    public Task InTransactionAsync(Func<Task> work, bool serialize, string conflict, CancellationToken ct) => work();
    public Task<PlatformPlan?> LockPlanAsync(Guid id, CancellationToken ct) => GetPlanForUpdateAsync(id, ct);
    public void Add(object entity)
    {
        Added.Add(entity);
        switch (entity)
        {
            case PlatformPlan row: Plans.Add(row); break;
            case FeatureDefinition row: Features.Add(row); break;
            case QuotaDefinition row: Quotas.Add(row); break;
            case PlanVersion row:
                row.Plan = Plans.Single(p => p.PlanId == row.PlanId);
                foreach (var feature in row.Features) feature.Feature = Features.Single(f => f.FeatureId == feature.FeatureId);
                foreach (var quota in row.Quotas) quota.Quota = Quotas.Single(q => q.QuotaId == quota.QuotaId);
                row.Plan.Versions.Add(row);
                break;
            default: throw new NotSupportedException(entity.GetType().Name);
        }
    }
    public void Remove(object entity)
    {
        Removed.Add(entity);
        if (entity is FeatureDefinition feature) Features.Remove(feature);
        if (entity is QuotaDefinition quota) Quotas.Remove(quota);
    }
    public Task SaveDeletionAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
}
