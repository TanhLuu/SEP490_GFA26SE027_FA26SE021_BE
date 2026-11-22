using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdatePlan;
public sealed record UpdatePlanCommand(Guid PlanId, UpdatePlatformPlanRequest Request) : ICommand<PlatformPlanResponse>;
