using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public sealed record SubscriptionPageData(TenantSubscription[] Items, int Count);
public sealed record SubscriptionCandidate(Guid TenantId, Guid SubscriptionId);
public sealed record SubscriptionInstructionRow(OutboxMessage Message, Guid TenantId, Guid PlanVersionId, SubscriptionOperation Operation);
public interface ISubscriptionReadStore
{
    Task<bool> ExistsAsync(Guid tenant, CancellationToken ct);
    Task<SubscriptionPageData> PageAsync(Guid tenant, int page, int size, CancellationToken ct);
    Task<TenantSubscription?> FindAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<TenantSubscription[]> ActiveAsync(Guid tenant, CancellationToken ct);
    Task<Tenant?> TenantAsync(Guid tenant, CancellationToken ct);
    Task<PlanVersion?> RenewalTargetAsync(Guid plan, DateTimeOffset now, CancellationToken ct);
    Task<PlanVersion> VersionDetailsAsync(Guid version, CancellationToken ct);
}

public interface ISubscriptionDetailStore
{
    Task<SubscriptionInstructionRow[]> InstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<OutboxMessage?> InvoiceRequestAsync(Guid subscription, CancellationToken ct);
    Task<AssociationRegistration> RegistrationAsync(Guid tenant, CancellationToken ct);
    Task<string> QuotaCodeAsync(Guid quota, CancellationToken ct);
    Task<bool> NoticeExistsAsync(Guid eventId, CancellationToken ct);
}

public interface ISubscriptionWriteStore
{
    Task<Tenant?> LockTenantAsync(Guid id, CancellationToken ct);
    Task LockPlanAsync(Guid id, CancellationToken ct);
    Task<PlanVersion?> LockVersionAsync(Guid id, CancellationToken ct);
    Task<PlanVersion> TrackedVersionAsync(Guid id, CancellationToken ct);
    void Add(object entity);
    Task SaveAsync(CancellationToken ct);
}

public interface ISubscriptionSessionStore
{
    Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, string? conflict = null, System.Data.IsolationLevel? isolation = null);
    void Clear();
}

public interface ISubscriptionMaintenanceStore
{
    Task<Guid[]> DueTenantsAsync(DateTimeOffset now, int batchSize, CancellationToken ct);
    Task<SubscriptionCandidate[]> OverdueAsync(DateTimeOffset now, DateTimeOffset cutoff, int batchSize, CancellationToken ct);
    Task<TenantSubscription[]> RenewalCandidatesAsync(DateTimeOffset now, int batchSize, CancellationToken ct);
}
