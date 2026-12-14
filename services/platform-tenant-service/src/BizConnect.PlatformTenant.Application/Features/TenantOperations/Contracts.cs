using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public interface ITenantOperationsReader
{
    Task<Tenant?> TenantAsync(Guid tenantId, CancellationToken ct);
    Task<TenantSubscription[]> SubscriptionsAsync(Guid tenantId, CancellationToken ct);
    Task<FeatureDefinition[]> FeaturesAsync(CancellationToken ct);
    Task<Guid[]> PlanFeaturesAsync(Guid planVersionId, CancellationToken ct);
    Task<TenantSetting[]> PreferencesAsync(Guid tenantId, CancellationToken ct);
    Task<PlanVersionQuota[]> PlanQuotasAsync(Guid planVersionId, CancellationToken ct);
    Task<Guid?> OwnerAsync(Guid tenantId, CancellationToken ct);
    Task<LegalVerificationCase[]> OwnedSuspensionsAsync(Guid tenantId, CancellationToken ct);
    /// <summary>Reverification requests still waiting for the association (draft or returned).</summary>
    Task<LegalVerificationCase[]> OpenRequestsAsync(Guid tenantId, CancellationToken ct);
}

public interface ITenantOperationsWriter
{
    Task<T> InLockAsync<T>(Guid tenantId, Func<Tenant?, Task<T>> work, CancellationToken ct);
    Task SaveAsync(string? conflictMessage, CancellationToken ct);
    void AddPreference(TenantSetting preference);
    void AddOutbox(OutboxMessage message);
}
