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
    /// <summary>The dossier not decided yet, first dossiers included; an association has at most one.</summary>
    Task<LegalVerificationCase?> OpenDossierAsync(Guid tenantId, CancellationToken ct);
    /// <summary>When the association entered its current suspension; null when it is not suspended.</summary>
    Task<DateTimeOffset?> SuspendedAtAsync(Guid tenantId, CancellationToken ct);
    /// <summary>The current status and, read with it, every move out of or back to ACTIVE, oldest first; null when the association does not exist.</summary>
    Task<TenantOperation?> OperationAsync(Guid tenantId, CancellationToken ct);
}

/// <param name="Changes">Rows that keep the association active or inactive (closing a suspended one, a manual hold) are left out.</param>
/// <param name="LastClosedAt">The newest close on record, kept after a reopening; null when it was never closed.</param>
public sealed record TenantOperation(Domain.Enums.TenantStatus Status, DateTimeOffset? ActivatedAt, IReadOnlyList<TenantOperationChange> Changes, DateTimeOffset? LastClosedAt);
public sealed record TenantOperationChange(bool Active, DateTimeOffset At);

public interface ITenantOperationsWriter
{
    Task<T> InLockAsync<T>(Guid tenantId, Func<Tenant?, Task<T>> work, CancellationToken ct);
    Task SaveAsync(string? conflictMessage, CancellationToken ct);
    void AddPreference(TenantSetting preference);
    void AddDossierHistory(AssociationVerificationHistory history);
    void AddOutbox(OutboxMessage message);
}
