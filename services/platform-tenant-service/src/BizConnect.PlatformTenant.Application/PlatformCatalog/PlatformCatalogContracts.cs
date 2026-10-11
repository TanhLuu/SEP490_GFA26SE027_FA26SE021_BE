using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Entities;
using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.PlatformCatalog;

public sealed record CreatePlatformPlanRequest(
    string? Code,
    string Name,
    string? Description,
    CatalogStatus Status,
    PlanConfigurationRequest? Configuration = null);

public sealed record UpdatePlatformPlanRequest(
    string Name,
    string? Description,
    CatalogStatus Status,
    PlanConfigurationRequest? Configuration = null);

public sealed record PlanConfigurationFeatureRequest(string Code,
    IReadOnlyCollection<PlanConfigurationQuotaRequest> Quotas);
public sealed record PlanConfigurationQuotaRequest(string Code, decimal LimitValue);
public sealed record PlanConfigurationRequest(decimal PriceAmount, BillingPeriod BillingPeriod,
    DateTimeOffset? EffectiveFrom, DateTimeOffset? EffectiveTo,
    IReadOnlyCollection<PlanConfigurationFeatureRequest> Features, Guid? ExpectedPlanVersionId = null, IReadOnlyList<PlanAiModel>? AiModels = null);

public sealed record CreateFeatureDefinitionRequest(
    string Code,
    string Name,
    string? Description,
    CatalogStatus Status);

public sealed record UpdateFeatureDefinitionRequest(
    string Name,
    string? Description,
    CatalogStatus Status);

public sealed record CreateQuotaDefinitionRequest(
    string Code,
    string Name,
    string Unit,
    string? Description);

public sealed record UpdateQuotaDefinitionRequest(
    string Name,
    string Unit,
    string? Description);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreatePlanVersionFeatureRequest(Guid FeatureId);

public sealed record CreatePlanVersionQuotaRequest(
    Guid QuotaId,
    decimal LimitValue);

public sealed record CreatePlanVersionRequest
{
    public IReadOnlyList<PlanAiModel>? AiModels { get; init; }

    public int VersionNo { get; init; }

    public decimal PriceAmount { get; init; }

    public BillingPeriod? BillingPeriod { get; init; }

    public DateTimeOffset EffectiveFrom { get; init; }

    public DateTimeOffset? EffectiveTo { get; init; }

    public IReadOnlyCollection<CreatePlanVersionFeatureRequest> Features { get; init; } = [];

    public IReadOnlyCollection<CreatePlanVersionQuotaRequest> Quotas { get; init; } = [];
}

public sealed record PlatformPlanResponse(
    Guid PlanId,
    string Code,
    string Name,
    string? Description,
    CatalogStatus Status,
    DateTimeOffset CreatedAt,
    PlanVersionResponse? Configuration = null);

public sealed record PlanVersionSummaryResponse(
    Guid PlanVersionId,
    int VersionNo,
    decimal PriceAmount,
    BillingPeriod BillingPeriod,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo);

public sealed record PlatformPlanListItemResponse(
    Guid PlanId,
    string Code,
    string Name,
    string? Description,
    CatalogStatus Status,
    IReadOnlyCollection<PlanVersionSummaryResponse> Versions);

public sealed record FeatureDefinitionResponse(
    Guid FeatureId,
    string Code,
    string Name,
    string? Description,
    CatalogStatus Status);

public sealed record QuotaDefinitionResponse(
    Guid QuotaId,
    string Code,
    string Name,
    string Unit,
    string? Description);

public sealed record PlanVersionFeatureResponse(
    Guid FeatureId,
    string Code,
    string Name,
    CatalogStatus Status);

public sealed record PlanVersionQuotaResponse(
    Guid QuotaId,
    string Code,
    string Name,
    string Unit,
    decimal LimitValue);

public sealed record PlanVersionResponse(
    Guid PlanVersionId,
    Guid PlanId,
    int VersionNo,
    decimal PriceAmount,
    BillingPeriod BillingPeriod,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    DateTimeOffset CreatedAt,
    IReadOnlyCollection<PlanVersionFeatureResponse> Features,
    IReadOnlyCollection<PlanVersionQuotaResponse> Quotas, IReadOnlyList<PlanAiModel>? AiModels = null);

public sealed record PlatformPlanDetailResponse(
    Guid PlanId,
    string Code,
    string Name,
    string? Description,
    CatalogStatus Status,
    DateTimeOffset CreatedAt,
    IReadOnlyCollection<PlanVersionResponse> Versions);
