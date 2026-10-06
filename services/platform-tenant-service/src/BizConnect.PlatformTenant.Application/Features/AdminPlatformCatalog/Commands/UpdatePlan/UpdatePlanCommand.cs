using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdatePlan;

public sealed record UpdatePlanCommand(
    Guid PlanId,
    UpdatePlatformPlanRequest Request) : ICommand<PlatformPlanResponse>;
