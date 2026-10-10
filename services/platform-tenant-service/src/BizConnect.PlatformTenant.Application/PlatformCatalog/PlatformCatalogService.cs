using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.PlatformCatalog;

public sealed class PlatformCatalogService(
    IPlatformCatalogRepository repository,
    TimeProvider timeProvider) : IPlatformCatalogService
{
    public async Task<PlatformPlanDetailResponse> GetAdminPlanAsync(Guid planId, CancellationToken ct) =>
        MapPlanDetail(await repository.GetPlanWithVersionsAsync(planId, ct)
            ?? throw new NotFoundException($"Platform plan '{planId}' was not found."));

    public Task DeleteDefinitionAsync(Guid id, bool feature, CancellationToken ct) => repository.DeleteDefinitionAsync(id, feature, ct);
    public async Task<IReadOnlyList<PlatformPlanListItemResponse>> GetApplicantPlansAsync(
        CancellationToken cancellationToken)
    {
        var plans = await repository.GetActivePlansWithVersionsAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();

        return plans
            .OrderBy(plan => plan.Code)
            .Select(plan => new PlatformPlanListItemResponse(
                plan.PlanId,
                plan.Code,
                plan.Name,
                plan.Description,
                plan.Status,
                plan.Versions
                    .Where(version => version.EffectiveFrom <= now
                        && (!version.EffectiveTo.HasValue || version.EffectiveTo > now))
                    .OrderByDescending(version => version.VersionNo)
                    .Select(MapVersionSummary)
                    .ToArray()))
            .ToArray();
    }

    public async Task<PlatformPlanDetailResponse> GetApplicantPlanAsync(
        Guid planId,
        CancellationToken cancellationToken)
    {
        var plan = await repository.GetActivePlanWithVersionsAsync(planId, cancellationToken)
            ?? throw new NotFoundException($"Active platform plan '{planId}' was not found.");

        return MapPlanDetail(plan);
    }

    public async Task<PlatformPlanResponse> CreatePlanAsync(
        CreatePlatformPlanRequest request,
        CancellationToken cancellationToken)
    {
        var plan = PlatformPlan.Create(
            string.IsNullOrWhiteSpace(request.Code) ? $"PLAN_{Guid.NewGuid():N}" : request.Code,
            request.Name,
            request.Description,
            request.Status,
            timeProvider.GetUtcNow());

        if (await repository.PlanCodeExistsAsync(plan.Code, cancellationToken))
        {
            throw new ConflictException($"Platform plan code '{plan.Code}' already exists.");
        }

        if (request.Configuration is { } configuration)
        {
            ImplementedCatalog.ValidateConfiguration(configuration, timeProvider.GetUtcNow());
            await repository.SaveConfiguredPlanAsync(plan, true, configuration, timeProvider.GetUtcNow(), cancellationToken);
            return MapPlan((await repository.GetPlanWithVersionsAsync(plan.PlanId, cancellationToken))!);
        }
        await repository.AddPlanAsync(plan, cancellationToken);
        return MapPlan(plan);
    }

    public async Task<IReadOnlyList<PlatformPlanResponse>> GetPlansAsync(
        CatalogStatus? status,
        CancellationToken cancellationToken)
    {
        EnsureDefinedStatus(status);
        var plans = await repository.GetPlansAsync(status, cancellationToken);
        return plans.OrderBy(plan => plan.Code).Select(MapPlan).ToArray();
    }

    public async Task<PlatformPlanResponse> UpdatePlanAsync(
        Guid planId,
        UpdatePlatformPlanRequest request,
        CancellationToken cancellationToken)
    {
        var plan = await repository.GetPlanForUpdateAsync(planId, cancellationToken)
            ?? throw new NotFoundException($"Platform plan '{planId}' was not found.");

        plan.UpdateMetadata(request.Name, request.Description, request.Status);
        if (request.Configuration is { } configuration)
        {
            ImplementedCatalog.ValidateConfiguration(configuration, timeProvider.GetUtcNow());
            await repository.SaveConfiguredPlanAsync(plan, false, configuration, timeProvider.GetUtcNow(), cancellationToken);
            return MapPlan((await repository.GetPlanWithVersionsAsync(planId, cancellationToken))!);
        }
        await repository.SaveChangesAsync(cancellationToken);
        return MapPlan((await repository.GetPlanWithVersionsAsync(planId, cancellationToken))!);
    }

    public async Task<PlanVersionResponse> CreatePlanVersionAsync(
        Guid planId,
        CreatePlanVersionRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Features is null || request.Quotas is null)
        {
            throw new ApplicationValidationException(
                "Features and Quotas must be JSON arrays; use an empty array when no mappings are needed.");
        }

        if (!request.BillingPeriod.HasValue)
        {
            throw new ApplicationValidationException("BillingPeriod is required.");
        }

        if (request.VersionNo < 0) throw new ApplicationValidationException("VersionNo must not be negative; omit it for automatic numbering.");
        if (request.Quotas.Any(q => q.LimitValue < 0 || q.LimitValue != decimal.Truncate(q.LimitValue)))
            throw new ApplicationValidationException("Membership/event limits must be non-negative whole numbers. Zero permits no additional usage.");

        var planVersion = PlanVersion.Create(
            planId,
            request.VersionNo == 0 ? 1 : request.VersionNo,
            request.PriceAmount,
            request.BillingPeriod.Value,
            request.EffectiveFrom,
            request.EffectiveTo,
            timeProvider.GetUtcNow(),
            request.Features.Select(item => item.FeatureId),
            request.Quotas.Select(item => (item.QuotaId, item.LimitValue)));

        var plan = await repository.GetPlanForUpdateAsync(planId, cancellationToken)
            ?? throw new NotFoundException($"Platform plan '{planId}' was not found.");

        var featureIds = request.Features.Select(item => item.FeatureId).ToArray();
        var features = await repository.GetFeaturesByIdsAsync(featureIds, cancellationToken);
        if (features.Any(f => !ImplementedCatalog.Definition.Features.Any(c => c.Code == f.Code)))
            throw new ApplicationValidationException("New plans can include only implemented system capabilities.");
        EnsureAllReferencesExist(
            featureIds,
            features.Select(feature => feature.FeatureId),
            "FeatureDefinition");
        var inactiveFeatureIds = features
            .Where(feature => feature.Status != CatalogStatus.ACTIVE)
            .Select(feature => feature.FeatureId)
            .ToArray();
        if (inactiveFeatureIds.Length > 0)
        {
            throw new ApplicationValidationException(
                $"New PlanVersions can reference only ACTIVE features. Inactive FeatureDefinition IDs: {string.Join(", ", inactiveFeatureIds)}.");
        }

        var quotaIds = request.Quotas.Select(item => item.QuotaId).ToArray();
        var quotas = await repository.GetQuotasByIdsAsync(quotaIds, cancellationToken);
        if (quotas.Any(q => !ImplementedCatalog.Definition.Quotas.Any(c => c.Code == q.Code)))
            throw new ApplicationValidationException("New plans can include only implemented system quotas.");
        EnsureAllReferencesExist(
            quotaIds,
            quotas.Select(quota => quota.QuotaId),
            "QuotaDefinition");

        await repository.AddPlanVersionAtomicAsync(planVersion, cancellationToken, request.VersionNo == 0);

        var persisted = await repository.GetPlanVersionWithDetailsAsync(
            planVersion.PlanVersionId,
            cancellationToken)
            ?? throw new InvalidOperationException("The created PlanVersion could not be reloaded.");

        return MapPlanVersion(persisted);
    }

    public async Task<IReadOnlyList<FeatureDefinitionResponse>> GetFeaturesAsync(
        CatalogStatus? status,
        CancellationToken cancellationToken)
    {
        EnsureDefinedStatus(status);
        var features = await repository.GetFeaturesAsync(status, cancellationToken);
        return features.OrderBy(feature => feature.Code).Select(MapFeature).ToArray();
    }

    public async Task<FeatureDefinitionResponse> CreateFeatureAsync(
        CreateFeatureDefinitionRequest request,
        CancellationToken cancellationToken)
    {
        if (!ImplementedCatalog.Definition.Features.Any(c => c.Code == request.Code))
            throw new ApplicationValidationException("Choose an implemented system capability.");
        var feature = FeatureDefinition.Create(
            request.Code,
            request.Name,
            request.Description,
            request.Status);

        if (await repository.FeatureCodeExistsAsync(feature.Code, cancellationToken))
        {
            throw new ConflictException($"Feature code '{feature.Code}' already exists.");
        }

        await repository.AddFeatureAsync(feature, cancellationToken);
        return MapFeature(feature);
    }

    public async Task<FeatureDefinitionResponse> UpdateFeatureAsync(
        Guid featureId,
        UpdateFeatureDefinitionRequest request,
        CancellationToken cancellationToken)
    {
        var feature = await repository.GetFeatureForUpdateAsync(featureId, cancellationToken)
            ?? throw new NotFoundException($"FeatureDefinition '{featureId}' was not found.");

        if (ImplementedCatalog.Definition.Features.Any(f => f.Code == feature.Code && f.IsCore) && request.Status != CatalogStatus.ACTIVE)
            throw new ApplicationValidationException("Basic membership access cannot be deactivated. Configure its quota instead.");
        feature.UpdateMetadata(request.Name, request.Description, request.Status);
        await repository.SaveChangesAsync(cancellationToken);
        return MapFeature(feature);
    }

    public async Task<IReadOnlyList<QuotaDefinitionResponse>> GetQuotasAsync(
        CancellationToken cancellationToken)
    {
        var quotas = await repository.GetQuotasAsync(cancellationToken);
        return quotas.OrderBy(quota => quota.Code).Select(MapQuota).ToArray();
    }

    public async Task<QuotaDefinitionResponse> CreateQuotaAsync(
        CreateQuotaDefinitionRequest request,
        CancellationToken cancellationToken)
    {
        var supported = ImplementedCatalog.Definition.Quotas.SingleOrDefault(c => c.Code == request.Code)
            ?? throw new ApplicationValidationException("Choose an implemented system quota.");
        var quota = QuotaDefinition.Create(
            request.Code,
            request.Name,
            supported.Unit,
            request.Description);

        if (await repository.QuotaCodeExistsAsync(quota.Code, cancellationToken))
        {
            throw new ConflictException($"Quota code '{quota.Code}' already exists.");
        }

        await repository.AddQuotaAsync(quota, cancellationToken);
        return MapQuota(quota);
    }

    public async Task<QuotaDefinitionResponse> UpdateQuotaAsync(
        Guid quotaId,
        UpdateQuotaDefinitionRequest request,
        CancellationToken cancellationToken)
    {
        var quota = await repository.GetQuotaForUpdateAsync(quotaId, cancellationToken)
            ?? throw new NotFoundException($"QuotaDefinition '{quotaId}' was not found.");

        var unit = ImplementedCatalog.Definition.Quotas.SingleOrDefault(c => c.Code == quota.Code)?.Unit ?? request.Unit;
        quota.UpdateMetadata(request.Name, unit, request.Description);
        await repository.SaveChangesAsync(cancellationToken);
        return MapQuota(quota);
    }

    private static void EnsureAllReferencesExist(
        IReadOnlyCollection<Guid> requestedIds,
        IEnumerable<Guid> existingIds,
        string resourceName)
    {
        var existing = existingIds.ToHashSet();
        var missing = requestedIds.Where(id => !existing.Contains(id)).Distinct().ToArray();
        if (missing.Length > 0)
        {
            throw new NotFoundException(
                $"{resourceName} IDs were not found: {string.Join(", ", missing)}.");
        }
    }

    private static void EnsureDefinedStatus(CatalogStatus? status)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            throw new ApplicationValidationException("Status has an unsupported value.");
        }
    }

    private static PlatformPlanResponse MapPlan(PlatformPlan plan) =>
        new(
            plan.PlanId,
            plan.Code,
            plan.Name,
            plan.Description,
            plan.Status,
            plan.CreatedAt,
            plan.Versions.OrderByDescending(v => v.VersionNo).Select(MapPlanVersion).FirstOrDefault());

    private static PlatformPlanDetailResponse MapPlanDetail(PlatformPlan plan) =>
        new(
            plan.PlanId,
            plan.Code,
            plan.Name,
            plan.Description,
            plan.Status,
            plan.CreatedAt,
            plan.Versions
                .OrderByDescending(version => version.VersionNo)
                .Select(MapPlanVersion)
                .ToArray());

    private static PlanVersionSummaryResponse MapVersionSummary(PlanVersion version) =>
        new(
            version.PlanVersionId,
            version.VersionNo,
            version.PriceAmount,
            version.BillingPeriod,
            version.EffectiveFrom,
            version.EffectiveTo);

    private static PlanVersionResponse MapPlanVersion(PlanVersion version) =>
        new(
            version.PlanVersionId,
            version.PlanId,
            version.VersionNo,
            version.PriceAmount,
            version.BillingPeriod,
            version.EffectiveFrom,
            version.EffectiveTo,
            version.CreatedAt,
            version.Features
                .OrderBy(item => item.Feature.Code)
                .Select(item => new PlanVersionFeatureResponse(
                    item.FeatureId,
                    item.Feature.Code,
                    item.Feature.Name,
                    item.Feature.Status))
                .ToArray(),
            version.Quotas
                .OrderBy(item => item.Quota.Code)
                .Select(item => new PlanVersionQuotaResponse(
                    item.QuotaId,
                    item.Quota.Code,
                    item.Quota.Name,
                    item.Quota.Unit,
                    item.LimitValue))
                .ToArray());

    private static FeatureDefinitionResponse MapFeature(FeatureDefinition feature) =>
        new(
            feature.FeatureId,
            feature.Code,
            feature.Name,
            feature.Description,
            feature.Status);

    private static QuotaDefinitionResponse MapQuota(QuotaDefinition quota) =>
        new(
            quota.QuotaId,
            quota.Code,
            quota.Name,
            quota.Unit,
            quota.Description);
}
