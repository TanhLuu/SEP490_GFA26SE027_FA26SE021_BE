using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreatePlan;
public sealed record CreatePlanCommand(CreatePlatformPlanRequest Request) : ICommand<PlatformPlanResponse>;
