using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.ActivateEngagementModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiProvider;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteEngagementModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.SetEngagementModelThreshold;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TrainEngagementModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiRuntime;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiProvider;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateFeature;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreatePlan;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateQuota;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.DeleteCatalogDefinition;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateFeature;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdatePlan;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateQuota;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Behaviors;

/// <summary>One administrative change for the audit log; ResourceId is null for settings keyed by code.</summary>
public sealed record AdminActivityEntry(string Action, string ResourceType, Guid? ResourceId);

/// <summary>The Super Admin commands recorded in the platform audit log once they succeed.</summary>
public static class AdminActivityRules
{
    public static AdminActivityEntry? Describe(object request, object? response) => request switch
    {
        CreatePlanCommand => new("PlatformPlan_CREATED", "PlatformPlan", (response as PlatformPlanResponse)?.PlanId),
        UpdatePlanCommand c => new("PlatformPlan_UPDATED", "PlatformPlan", c.PlanId),
        CreateFeatureCommand => new("PlatformFeature_CREATED", "PlatformFeature", (response as FeatureDefinitionResponse)?.FeatureId),
        UpdateFeatureCommand c => new("PlatformFeature_UPDATED", "PlatformFeature", c.FeatureId),
        CreateQuotaCommand => new("PlatformQuota_CREATED", "PlatformQuota", (response as QuotaDefinitionResponse)?.QuotaId),
        UpdateQuotaCommand c => new("PlatformQuota_UPDATED", "PlatformQuota", c.QuotaId),
        DeleteCatalogDefinitionCommand c => c.Feature
            ? new("PlatformFeature_DELETED", "PlatformFeature", c.Id) : new("PlatformQuota_DELETED", "PlatformQuota", c.Id),
        UpdateAiProviderCommand => new("AiProvider_UPDATED", "AiProvider", null),
        DeleteAiProviderCommand => new("AiProvider_DELETED", "AiProvider", null),
        UpdateAiRuntimeCommand => new("AiRuntime_UPDATED", "AiRuntime", null),
        UpdateAiModelCommand => new("AiModel_UPDATED", "AiModel", null),
        DeleteAiModelCommand => new("AiModel_DELETED", "AiModel", null),
        ActivateEngagementModelCommand c => new("EngagementModel_ACTIVATED", "EngagementModel", c.ModelId),
        SetEngagementModelThresholdCommand c => new("EngagementModel_THRESHOLD_CHANGED", "EngagementModel", c.ModelId),
        DeleteEngagementModelCommand c => new("EngagementModel_DELETED", "EngagementModel", c.ModelId),
        TrainEngagementModelCommand => new("EngagementModel_TRAINED", "EngagementModel", null),
        _ => null
    };
}

/// <summary>Records a successful administrative command; a failed one throws before it is recorded.</summary>
public sealed class AdminActivityBehavior<TRequest, TResponse>(IAdminActivityLog log) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var response = await next();
        if (AdminActivityRules.Describe(request, response) is { } entry)
            await log.RecordAsync(entry.Action, entry.ResourceType, entry.ResourceId, null, cancellationToken);
        return response;
    }
}
