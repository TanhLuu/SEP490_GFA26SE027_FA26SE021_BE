using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreatePlanVersion;
public sealed record CreatePlanVersionCommand(Guid PlanId, CreatePlanVersionRequest Request) : ICommand<PlanVersionResponse>;
