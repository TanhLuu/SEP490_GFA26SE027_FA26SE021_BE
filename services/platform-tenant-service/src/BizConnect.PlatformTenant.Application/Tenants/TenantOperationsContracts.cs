using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record CreateFeatureOverrideRequest(
    Guid FeatureId,
    bool IsEnabled,
    string Reason,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo);

public sealed record FeatureSummaryResponse(Guid FeatureId, string Code, string Name);

public sealed record TenantFeatureOverrideResponse(
    Guid OverrideId,
    Guid TenantId,
    FeatureSummaryResponse Feature,
    bool IsEnabled,
    string Reason,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    Guid CreatedByAccountId,
    DateTimeOffset CreatedAt);

public sealed record CreateQuotaOverrideRequest(
    Guid QuotaId,
    decimal LimitValue,
    string Reason,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo);

public sealed record QuotaSummaryResponse(
    Guid QuotaId,
    string Code,
    string Name,
    string Unit);

public sealed record TenantQuotaOverrideResponse(
    Guid OverrideId,
    Guid TenantId,
    QuotaSummaryResponse Quota,
    decimal LimitValue,
    string Reason,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    Guid CreatedByAccountId,
    DateTimeOffset CreatedAt);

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

public sealed record TenantLifecycleRequest(string Reason);

public sealed record TenantLifecycleResponse(
    Guid TenantId,
    TenantStatus Status,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset UpdatedAt,
    long Version,
    bool WasAlreadyApplied);

public sealed record TenantExportPackageResponse(
    Guid ExportPackageId,
    Guid TenantId,
    Guid RequestedByAccountId,
    TenantExportPackageStatus Status,
    bool ObjectAvailable,
    string? ObjectKey,
    string? ManifestChecksumSha256,
    long? RecordCount,
    DateTimeOffset? GeneratedAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt);

public sealed record CompleteTenantExportPackage(
    string ObjectKey,
    string ManifestChecksumSha256,
    long RecordCount,
    DateTimeOffset GeneratedAt,
    DateTimeOffset ExpiresAt);
