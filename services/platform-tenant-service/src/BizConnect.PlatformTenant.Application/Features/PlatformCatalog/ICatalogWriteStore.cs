using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public interface ICatalogWriteStore
{
    Task AddPlanAsync(PlatformPlan plan, CancellationToken cancellationToken);
    Task AddFeatureAsync(FeatureDefinition feature, CancellationToken cancellationToken);
    Task AddQuotaAsync(QuotaDefinition quota, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task InTransactionAsync(Func<Task> work, bool serializeDefinitions, string conflict, CancellationToken ct);
    Task<PlatformPlan?> LockPlanAsync(Guid id, CancellationToken ct);
    void Add(object entity);
    void Remove(object entity);
    Task SaveDeletionAsync(CancellationToken ct);
}
