using MediatR;

using BizConnect.PlatformTenant.Domain.Rules;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;


namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdatePlan;
public sealed class UpdatePlanCommandHandler(ICatalogWriteStore writer, IPlanCatalogStore planStore, TimeProvider timeProvider, PlatformCatalogActions platformCatalogActions) : IRequestHandler<UpdatePlanCommand, PlatformPlanResponse>
{
    public async Task<PlatformPlanResponse> Handle(UpdatePlanCommand message, CancellationToken cancellationToken)
    {
        Guid planId = message.PlanId;
        UpdatePlatformPlanRequest request = message.Request;
        var plan = await planStore.GetPlanForUpdateAsync(planId, cancellationToken) ?? throw new NotFoundException($"Platform plan '{planId}' was not found.");
        plan.UpdateMetadata(request.Name, request.Description, request.Status);
        if (request.Configuration is { } configuration)
        {
            ImplementedCatalog.ValidateConfiguration(configuration, timeProvider.GetUtcNow());
            await platformCatalogActions.SavePlanConfigurationAsync(plan, false, configuration, timeProvider.GetUtcNow(), cancellationToken);
            return MapPlan((await planStore.GetPlanWithVersionsAsync(planId, cancellationToken))!);
        }

        await writer.SaveChangesAsync(cancellationToken);
        return MapPlan((await planStore.GetPlanWithVersionsAsync(planId, cancellationToken))!);
    }
}
