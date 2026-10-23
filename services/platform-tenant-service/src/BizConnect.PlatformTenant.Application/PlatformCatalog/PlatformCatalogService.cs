using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.PlatformCatalog;

public sealed class PlatformCatalogService(
    IPlatformCatalogRepository repository,
    TimeProvider timeProvider, IAiAdministrationClient? aiClient = null, BizConnect.Caching.IReadCache? cache = null) : IPlatformCatalogService
{
    public async Task<PlatformPlanDetailResponse> GetAdminPlanAsync(Guid planId, CancellationToken ct) =>
        MapPlanDetail(await repository.GetPlanWithVersionsAsync(planId, ct)
            ?? throw new NotFoundException($"Platform plan '{planId}' was not found."));

    public Task DeleteDefinitionAsync(Guid id, bool feature, CancellationToken ct) => repository.DeleteDefinitionAsync(id, feature, ct);
    public async Task<IReadOnlyList<PlatformPlanListItemResponse>> GetApplicantPlansAsync(
        CancellationToken cancellationToken)
    {
        return cache is null ? await ApplicantPlansSource(cancellationToken)
            : await cache.ReadAsync("platform", "public-plans", "active", 30, ApplicantPlansSource, cancellationToken);
    }

    private async Task<IReadOnlyList<PlatformPlanListItemResponse>> ApplicantPlansSource(CancellationToken cancellationToken)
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
            await ValidateAiModelsAsync(configuration.AiModels,
                ImplementedCatalog.RequiresAiModels(configuration.Features.Select(f => f.Code), configuration.Features.SelectMany(f => f.Quotas).Select(q => (q.Code, q.LimitValue))), cancellationToken, configuration.Features.Any(f => f.Code == "B2B_NETWORKING"));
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
            var latest = (await repository.GetPlanWithVersionsAsync(planId, cancellationToken))!.Versions.OrderByDescending(v => v.VersionNo).FirstOrDefault();
            if (!MatchesConfiguration(latest, configuration))
                await ValidateAiModelsAsync(configuration.AiModels ?? latest?.AiModels,
                    ImplementedCatalog.RequiresAiModels(configuration.Features.Select(f => f.Code), configuration.Features.SelectMany(f => f.Quotas).Select(q => (q.Code, q.LimitValue))), cancellationToken, configuration.Features.Any(f => f.Code == "B2B_NETWORKING"));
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

        ImplementedCatalog.ValidatePrice(request.PriceAmount);
        var planVersion = PlanVersion.Create(
            planId,
            request.VersionNo == 0 ? 1 : request.VersionNo,
            request.PriceAmount,
            request.BillingPeriod.Value,
            request.EffectiveFrom,
            request.EffectiveTo,
            timeProvider.GetUtcNow(),
            request.Features.Select(item => item.FeatureId),
            request.Quotas.Select(item => (item.QuotaId, item.LimitValue)), request.AiModels);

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

        foreach (var item in request.Quotas)
        {
            var code = quotas.Single(q => q.QuotaId == item.QuotaId).Code;
            ImplementedCatalog.ValidateAiLimit(code, item.LimitValue);
            var definition = ImplementedCatalog.Definition.Quotas.Single(q => q.Code == code);
            if (!features.Any(f => f.Code == definition.FeatureCode))
                throw new ApplicationValidationException("Hạn mức phải thuộc chức năng được chọn trong cùng gói.");
        }
        foreach (var definition in ImplementedCatalog.Definition.Quotas.Where(q => q.Required && features.Any(f => f.Code == q.FeatureCode)))
            if (!quotas.Any(q => q.Code == definition.Code)) throw new ApplicationValidationException("Thiếu hạn mức bắt buộc của chức năng đã chọn.");
        await ValidateAiModelsAsync(request.AiModels, ImplementedCatalog.RequiresAiModels(features.Select(f => f.Code), request.Quotas.Select(q => (quotas.Single(d => d.QuotaId == q.QuotaId).Code, q.LimitValue))), cancellationToken,
            features.Any(f => f.Code == "B2B_NETWORKING"));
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

    private static bool MatchesConfiguration(PlanVersion? version, PlanConfigurationRequest configuration) => version is not null &&
        version.PriceAmount == configuration.PriceAmount && version.BillingPeriod == configuration.BillingPeriod &&
        (configuration.EffectiveFrom is null || configuration.EffectiveFrom == version.EffectiveFrom) && configuration.EffectiveTo == version.EffectiveTo &&
        version.Features.Select(f => f.Feature.Code).ToHashSet().SetEquals(configuration.Features.Select(f => f.Code)) &&
        version.Quotas.Select(q => (q.Quota.Code, q.LimitValue)).ToHashSet().SetEquals(configuration.Features.SelectMany(f => f.Quotas).Select(q => (q.Code, q.LimitValue))) &&
        (version.AiModels ?? []).SequenceEqual(configuration.AiModels ?? version.AiModels ?? []);

    private async Task ValidateAiModelsAsync(IReadOnlyList<PlanAiModel>? models, bool aiEnabled, CancellationToken ct, bool matchingEnabled = false)
    {
        if (models is null)
        {
            if (aiEnabled) throw new ApplicationValidationException("Select AI models for the new package configuration.");
            return;
        }
        if (models.Count > 8 || models.Distinct().Count() != models.Count ||
            models.Any(m => m is null || !System.Text.RegularExpressions.Regex.IsMatch(m.ProviderCode ?? "", "^[A-Za-z0-9._:-]{1,64}$") ||
                !System.Text.RegularExpressions.Regex.IsMatch(m.ModelCode ?? "", "^[A-Za-z0-9._:-]{1,64}$")) ||
            (aiEnabled && models.Count == 0) || (!aiEnabled && models.Count != 0))
            throw new ApplicationValidationException("AI-enabled packages require one to eight distinct CHAT/EMBEDDING models; packages without AI must have no models.");
        if (models.Count == 0) return;
        if (aiClient is null) throw new AiAdministrationFailure(503, "AI_ADMIN_NOT_CONFIGURED");
        var correlation = Guid.NewGuid().ToString("D");
        var providers = (AiProviderResponse[])await aiClient.SendAsync(AiAdminOperation.Providers, null, null, null, correlation, ct);
        var catalog = (AiModelResponse[])await aiClient.SendAsync(AiAdminOperation.Models, null, null, null, correlation, ct);
        if (!models.Any(entry => providers.Any(p => p.Code == entry.ProviderCode && p.IsEnabled &&
            catalog.Any(m => m.ProviderId == p.Id && m.Code == entry.ModelCode && m.IsEnabled && m.ModelKind == "CHAT"))))
            throw new ApplicationValidationException("AI-enabled packages require at least one enabled CHAT model.");
        if (matchingEnabled && !models.Any(entry => providers.Any(p => p.Code == entry.ProviderCode && p.IsEnabled &&
            catalog.Any(m => m.ProviderId == p.Id && m.Code == entry.ModelCode && m.IsEnabled && m.ModelKind == "EMBEDDING"))))
            throw new ApplicationValidationException("Giao thương B2B cần model EMBEDDING để matching AI theo nội dung.");
        foreach (var entry in models)
        {
            var provider = providers.SingleOrDefault(p => p.Code == entry.ProviderCode && p.IsEnabled);
            if (provider is null || !catalog.Any(m => m.ProviderId == provider.Id && m.Code == entry.ModelCode && m.IsEnabled && m.ModelKind is "CHAT" or "EMBEDDING"))
                throw new ApplicationValidationException("Choose enabled CHAT/EMBEDDING models belonging to enabled AI providers.");
        }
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
                .ToArray(), version.AiModels);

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
