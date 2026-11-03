using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreatePlanVersion;
public sealed class CreatePlanVersionCommandHandler(ICatalogWriteStore writer, IFeatureCatalogStore featureStore, IPlanCatalogStore planStore, IQuotaCatalogStore quotaStore, TimeProvider timeProvider, IAiAdministrationClient? aiClient = null) : IRequestHandler<CreatePlanVersionCommand, PlanVersionResponse>
{
    public async Task<PlanVersionResponse> Handle(CreatePlanVersionCommand message, CancellationToken token)
    {
        Guid planId = message.PlanId;
        CreatePlanVersionRequest request = message.Request;
        CancellationToken cancellationToken = token;
        if (request.Features is null || request.Quotas is null)
        {
            throw new ApplicationValidationException("Features and Quotas must be JSON arrays; use an empty array when no mappings are needed.");
        }

        if (!request.BillingPeriod.HasValue)
        {
            throw new ApplicationValidationException("BillingPeriod is required.");
        }

        if (request.VersionNo < 0)
            throw new ApplicationValidationException("VersionNo must not be negative; omit it for automatic numbering.");
        if (request.Quotas.Any(q => q.LimitValue < 0 || q.LimitValue != decimal.Truncate(q.LimitValue)))
            throw new ApplicationValidationException("Membership/event limits must be non-negative whole numbers. Zero permits no additional usage.");
        ImplementedCatalog.ValidatePrice(request.PriceAmount);
        var planVersion = PlanVersion.Create(planId, request.VersionNo == 0 ? 1 : request.VersionNo, request.PriceAmount, request.BillingPeriod.Value, request.EffectiveFrom, request.EffectiveTo, timeProvider.GetUtcNow(), request.Features.Select(item => item.FeatureId), request.Quotas.Select(item => (item.QuotaId, item.LimitValue)), request.AiModels);
        var plan = await planStore.GetPlanForUpdateAsync(planId, cancellationToken) ?? throw new NotFoundException($"Platform plan '{planId}' was not found.");
        var featureIds = request.Features.Select(item => item.FeatureId).ToArray();
        var features = await featureStore.GetFeaturesByIdsAsync(featureIds, cancellationToken);
        if (features.Any(f => !ImplementedCatalog.Definition.Features.Any(c => c.Code == f.Code)))
            throw new ApplicationValidationException("New plans can include only implemented system capabilities.");
        EnsureAllReferencesExist(featureIds, features.Select(feature => feature.FeatureId), "FeatureDefinition");
        var inactiveFeatureIds = features.Where(feature => feature.Status != CatalogStatus.ACTIVE).Select(feature => feature.FeatureId).ToArray();
        if (inactiveFeatureIds.Length > 0)
        {
            throw new ApplicationValidationException($"New PlanVersions can reference only ACTIVE features. Inactive FeatureDefinition IDs: {string.Join(", ", inactiveFeatureIds)}.");
        }

        var quotaIds = request.Quotas.Select(item => item.QuotaId).ToArray();
        var quotas = await quotaStore.GetQuotasByIdsAsync(quotaIds, cancellationToken);
        if (quotas.Any(q => !ImplementedCatalog.Definition.Quotas.Any(c => c.Code == q.Code)))
            throw new ApplicationValidationException("New plans can include only implemented system quotas.");
        EnsureAllReferencesExist(quotaIds, quotas.Select(quota => quota.QuotaId), "QuotaDefinition");
        foreach (var item in request.Quotas)
        {
            var code = quotas.Single(q => q.QuotaId == item.QuotaId).Code;
            ImplementedCatalog.ValidateAiLimit(code, item.LimitValue);
            var definition = ImplementedCatalog.Definition.Quotas.Single(q => q.Code == code);
            if (!features.Any(f => f.Code == definition.FeatureCode))
                throw new ApplicationValidationException("Hạn mức phải thuộc chức năng được chọn trong cùng gói.");
        }

        foreach (var definition in ImplementedCatalog.Definition.Quotas.Where(q => q.Required && features.Any(f => f.Code == q.FeatureCode)))
            if (!quotas.Any(q => q.Code == definition.Code))
                throw new ApplicationValidationException("Thiếu hạn mức bắt buộc của chức năng đã chọn.");
        await ValidateAiModelsAsync(request.AiModels, ImplementedCatalog.RequiresAiModels(features.Select(f => f.Code), request.Quotas.Select(q => (quotas.Single(d => d.QuotaId == q.QuotaId).Code, q.LimitValue))), cancellationToken, features.Any(f => f.Code == "B2B_NETWORKING"));
        await SaveVersionAsync(planVersion, cancellationToken, request.VersionNo == 0);
        var persisted = await planStore.GetPlanVersionWithDetailsAsync(planVersion.PlanVersionId, cancellationToken) ?? throw new InvalidOperationException("The created PlanVersion could not be reloaded.");
        return MapPlanVersion(persisted);
    }

    private async Task ValidateAiModelsAsync(IReadOnlyList<PlanAiModel>? models, bool aiEnabled, CancellationToken ct, bool matchingEnabled = false)
    {
        if (models is null)
        {
            if (aiEnabled)
                throw new ApplicationValidationException("Select AI models for the new package configuration.");
            return;
        }

        if (models.Count > 8 || models.Distinct().Count() != models.Count || models.Any(m => m is null || !System.Text.RegularExpressions.Regex.IsMatch(m.ProviderCode ?? "", "^[A-Za-z0-9._:-]{1,64}$") || !System.Text.RegularExpressions.Regex.IsMatch(m.ModelCode ?? "", "^[A-Za-z0-9._:-]{1,64}$")) || (aiEnabled && models.Count == 0) || (!aiEnabled && models.Count != 0))
            throw new ApplicationValidationException("AI-enabled packages require one to eight distinct CHAT/EMBEDDING models; packages without AI must have no models.");
        if (models.Count == 0)
            return;
        if (aiClient is null)
            throw new AiAdministrationFailure(503, "AI_ADMIN_NOT_CONFIGURED");
        var correlation = Guid.NewGuid().ToString("D");
        var providers = (AiProviderResponse[])await aiClient.SendAsync(AiAdminOperation.Providers, null, null, null, correlation, ct);
        var catalog = (AiModelResponse[])await aiClient.SendAsync(AiAdminOperation.Models, null, null, null, correlation, ct);
        if (!models.Any(entry => providers.Any(p => p.Code == entry.ProviderCode && p.IsEnabled && catalog.Any(m => m.ProviderId == p.Id && m.Code == entry.ModelCode && m.IsEnabled && m.ModelKind == "CHAT"))))
            throw new ApplicationValidationException("AI-enabled packages require at least one enabled CHAT model.");
        if (matchingEnabled && !models.Any(entry => providers.Any(p => p.Code == entry.ProviderCode && p.IsEnabled && catalog.Any(m => m.ProviderId == p.Id && m.Code == entry.ModelCode && m.IsEnabled && m.ModelKind == "EMBEDDING"))))
            throw new ApplicationValidationException("Giao thương B2B cần model EMBEDDING để matching AI theo nội dung.");
        foreach (var entry in models)
        {
            var provider = providers.SingleOrDefault(p => p.Code == entry.ProviderCode && p.IsEnabled);
            if (provider is null || !catalog.Any(m => m.ProviderId == provider.Id && m.Code == entry.ModelCode && m.IsEnabled && m.ModelKind is "CHAT" or "EMBEDDING"))
                throw new ApplicationValidationException("Choose enabled CHAT/EMBEDDING models belonging to enabled AI providers.");
        }
    }

    private async Task SaveVersionAsync(PlanVersion planVersion, CancellationToken cancellationToken, bool assignVersionNumber)
    {
        try
        {
            await writer.InTransactionAsync(async () =>
            {
                var plan = await writer.LockPlanAsync(planVersion.PlanId, cancellationToken);
                if (plan is null)
                {
                    throw new NotFoundException($"Platform plan '{planVersion.PlanId}' was not found.");
                }

                var versions = await planStore.VersionsAsync(planVersion.PlanId, false, cancellationToken);
                var established = versions.OrderByDescending(version => version.VersionNo).FirstOrDefault();
                if (established is not null && established.BillingPeriod != planVersion.BillingPeriod)
                    throw new ApplicationValidationException("The billing period of an established package cannot be changed. Create a separate package for a different period.");
                if (assignVersionNumber)
                    planVersion.AssignNewVersionNumber(checked((versions.Count == 0 ? 0 : versions.Max(v => v.VersionNo)) + 1));
                if (versions.Any(version => version.VersionNo == planVersion.VersionNo))
                {
                    throw new ConflictException($"Version {planVersion.VersionNo} already exists for platform plan '{planVersion.PlanId}'.");
                }

                var predecessor = versions.OrderByDescending(version => version.EffectiveFrom).FirstOrDefault();
                if (predecessor is not null)
                {
                    if (planVersion.EffectiveFrom <= predecessor.EffectiveFrom)
                    {
                        throw new ConflictException("A successor EffectiveFrom must be later than the latest PlanVersion EffectiveFrom. Historical versions are not reordered.");
                    }

                    if (predecessor.EffectiveTo.HasValue)
                    {
                        if (planVersion.EffectiveFrom < predecessor.EffectiveTo.Value)
                        {
                            throw new ConflictException("The effective period overlaps the latest PlanVersion.");
                        }
                    }
                    else
                    {
                        predecessor.CloseAt(planVersion.EffectiveFrom);
                    }
                }

                writer.Add(planVersion);
                await writer.SaveChangesAsync(cancellationToken);
            }, false, "The PlanVersion conflicts with existing catalog data.", cancellationToken);
        }
        catch (BizConnect.PlatformTenant.Domain.Exceptions.DomainValidationException exception)
        {
            throw new ConflictException("The predecessor PlanVersion could not be closed for this successor.", exception);
        }
    }
}
