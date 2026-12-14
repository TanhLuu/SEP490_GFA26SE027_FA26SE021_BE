using MediatR;

using BizConnect.PlatformTenant.Domain.Rules;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;


namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreatePlan;
public sealed class CreatePlanCommandHandler(ICatalogWriteStore writer, IPlanCatalogStore planStore, TimeProvider timeProvider, PlatformCatalogActions platformCatalogActions) : IRequestHandler<CreatePlanCommand, PlatformPlanResponse>
{
    public async Task<PlatformPlanResponse> Handle(CreatePlanCommand message, CancellationToken cancellationToken)
    {
        CreatePlatformPlanRequest request = message.Request;
        var plan = PlatformPlanRules.Create(string.IsNullOrWhiteSpace(request.Code) ? $"PLAN_{Guid.NewGuid():N}" : request.Code, request.Name, request.Description, request.Status, timeProvider.GetUtcNow());
        if (await planStore.PlanCodeExistsAsync(plan.Code, cancellationToken))
        {
            throw new ConflictException($"Platform plan code '{plan.Code}' already exists.");
        }

        if (request.Configuration is { } configuration)
        {
            ImplementedCatalog.ValidateConfiguration(configuration, timeProvider.GetUtcNow());
            await platformCatalogActions.SavePlanConfigurationAsync(plan, true, configuration, timeProvider.GetUtcNow(), cancellationToken);
            return MapPlan((await planStore.GetPlanWithVersionsAsync(plan.PlanId, cancellationToken))!);
        }

        await writer.AddPlanAsync(plan, cancellationToken);
        return MapPlan(plan);
    }
}
