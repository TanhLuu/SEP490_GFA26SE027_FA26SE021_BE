using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record QuotaSummaryResponse(
    Guid QuotaId,
    string Code,
    string Name,
    string Unit);

public sealed record EffectiveFeatureResponse(
    Guid FeatureId,
    string Code,
    string Name,
    bool IsEnabled,
    string Source,
    Guid? OverrideId,
    DateTimeOffset? EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    bool TenantEnabled,
    bool OperationalEnabled)
{
    // Keep IsEnabled as the legacy platform-entitlement alias, not operational availability.
    public bool PlatformEnabled => IsEnabled;
}

public sealed record UpdateTenantFeaturePreferenceRequest(
    [property: System.Text.Json.Serialization.JsonRequired] bool Enabled);

public sealed record EffectiveEntitlementsResponse(
    Guid TenantId,
    bool TenantOperational,
    DateTimeOffset EvaluatedAt,
    IReadOnlyCollection<EffectiveFeatureResponse> Features);

public sealed record EffectiveQuotaResponse(
    Guid QuotaId,
    string Code,
    string Name,
    string Unit,
    decimal LimitValue,
    string Source,
    Guid? OverrideId,
    DateTimeOffset? EffectiveFrom,
    DateTimeOffset? EffectiveTo);

public sealed record EffectiveQuotasResponse(
    Guid TenantId,
    bool TenantOperational,
    DateTimeOffset EvaluatedAt,
    IReadOnlyCollection<EffectiveQuotaResponse> Quotas);

public sealed record RecordTenantUsageSnapshot(
    Guid TenantId,
    Guid QuotaId,
    decimal UsageValue,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    DateTimeOffset CapturedAt);

public sealed record TenantUsageResponse(
    Guid UsageSnapshotId,
    QuotaSummaryResponse Quota,
    decimal UsageValue,
    decimal? EffectiveLimit,
    decimal? PercentageUsed,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    DateTimeOffset CapturedAt);

public sealed record TenantLifecycleResponse(
    Guid TenantId,
    TenantStatus Status,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset UpdatedAt,
    long Version,
    bool WasAlreadyApplied);
