using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public static class PlatformCatalogRules
{
    internal static bool MatchesConfiguration(PlanVersion? version, PlanConfigurationRequest configuration) => version is not null && version.PriceAmount == configuration.PriceAmount && version.BillingPeriod == configuration.BillingPeriod && (configuration.EffectiveFrom is null || configuration.EffectiveFrom == version.EffectiveFrom) && configuration.EffectiveTo == version.EffectiveTo && version.Features.Select(f => f.Feature.Code).ToHashSet().SetEquals(configuration.Features.Select(f => f.Code)) && version.Quotas.Select(q => (q.Quota.Code, q.LimitValue)).ToHashSet().SetEquals(configuration.Features.SelectMany(f => f.Quotas).Select(q => (q.Code, q.LimitValue))) && (version.AiModels ?? []).SequenceEqual(configuration.AiModels ?? version.AiModels ?? []);
    internal static void EnsureAllReferencesExist(IReadOnlyCollection<Guid> requestedIds, IEnumerable<Guid> existingIds, string resourceName)
    {
        var existing = existingIds.ToHashSet();
        var missing = requestedIds.Where(id => !existing.Contains(id)).Distinct().ToArray();
        if (missing.Length > 0)
        {
            throw new NotFoundException($"{resourceName} IDs were not found: {string.Join(", ", missing)}.");
        }
    }

    internal static void EnsureDefinedStatus(CatalogStatus? status)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            throw new ApplicationValidationException("Status has an unsupported value.");
        }
    }

    internal static PlatformPlanResponse MapPlan(PlatformPlan plan) => new(plan.PlanId, plan.Code, plan.Name, plan.Description, plan.Status, plan.CreatedAt, plan.Versions.OrderByDescending(v => v.VersionNo).Select(MapPlanVersion).FirstOrDefault());
    internal static PlatformPlanDetailResponse MapPlanDetail(PlatformPlan plan) => new(plan.PlanId, plan.Code, plan.Name, plan.Description, plan.Status, plan.CreatedAt, plan.Versions.OrderByDescending(version => version.VersionNo).Select(MapPlanVersion).ToArray());
    internal static PlanVersionSummaryResponse MapVersionSummary(PlanVersion version) => new(version.PlanVersionId, version.VersionNo, version.PriceAmount, version.BillingPeriod, version.EffectiveFrom, version.EffectiveTo);
    internal static PlanVersionResponse MapPlanVersion(PlanVersion version) => new(version.PlanVersionId, version.PlanId, version.VersionNo, version.PriceAmount, version.BillingPeriod, version.EffectiveFrom, version.EffectiveTo, version.CreatedAt, version.Features.OrderBy(item => item.Feature.Code).Select(item => new PlanVersionFeatureResponse(item.FeatureId, item.Feature.Code, item.Feature.Name, item.Feature.Status)).ToArray(), version.Quotas.OrderBy(item => item.Quota.Code).Select(item => new PlanVersionQuotaResponse(item.QuotaId, item.Quota.Code, item.Quota.Name, item.Quota.Unit, item.LimitValue)).ToArray(), version.AiModels);
    internal static FeatureDefinitionResponse MapFeature(FeatureDefinition feature) => new(feature.FeatureId, feature.Code, feature.Name, feature.Description, feature.Status);
    internal static QuotaDefinitionResponse MapQuota(QuotaDefinition quota) => new(quota.QuotaId, quota.Code, quota.Name, quota.Unit, quota.Description);
}
