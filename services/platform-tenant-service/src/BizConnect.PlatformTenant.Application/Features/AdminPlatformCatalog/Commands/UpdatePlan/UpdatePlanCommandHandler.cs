using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdatePlan;
public sealed class UpdatePlanCommandHandler(ICatalogWriteStore writer, IPlanCatalogStore planStore, MediatR.ISender mediator, TimeProvider timeProvider, IAiAdministrationClient? aiClient = null) : IRequestHandler<UpdatePlanCommand, PlatformPlanResponse>
{
    public async Task<PlatformPlanResponse> Handle(UpdatePlanCommand message, CancellationToken token)
    {
        Guid planId = message.PlanId;
        UpdatePlatformPlanRequest request = message.Request;
        CancellationToken cancellationToken = token;
        var plan = await planStore.GetPlanForUpdateAsync(planId, cancellationToken) ?? throw new NotFoundException($"Platform plan '{planId}' was not found.");
        plan.UpdateMetadata(request.Name, request.Description, request.Status);
        if (request.Configuration is { } configuration)
        {
            ImplementedCatalog.ValidateConfiguration(configuration, timeProvider.GetUtcNow());
            var latest = (await planStore.GetPlanWithVersionsAsync(planId, cancellationToken))!.Versions.OrderByDescending(v => v.VersionNo).FirstOrDefault();
            if (!MatchesConfiguration(latest, configuration))
                await ValidateAiModelsAsync(configuration.AiModels ?? latest?.AiModels, ImplementedCatalog.RequiresAiModels(configuration.Features.Select(f => f.Code), configuration.Features.SelectMany(f => f.Quotas).Select(q => (q.Code, q.LimitValue))), cancellationToken, configuration.Features.Any(f => f.Code == "B2B_NETWORKING"));
            await mediator.Send(new BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.SaveConfiguredPlan.SaveConfiguredPlanCommand(plan, false, configuration, timeProvider.GetUtcNow()), cancellationToken);
            return MapPlan((await planStore.GetPlanWithVersionsAsync(planId, cancellationToken))!);
        }

        await writer.SaveChangesAsync(cancellationToken);
        return MapPlan((await planStore.GetPlanWithVersionsAsync(planId, cancellationToken))!);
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
}
