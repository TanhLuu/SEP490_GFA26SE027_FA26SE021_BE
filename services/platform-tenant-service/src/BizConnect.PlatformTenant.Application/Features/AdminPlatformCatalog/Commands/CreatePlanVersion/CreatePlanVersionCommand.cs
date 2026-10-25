using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.PlatformCatalog;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreatePlanVersion;

public sealed record CreatePlanVersionCommand(
    Guid PlanId,
    CreatePlanVersionRequest Request) : ICommand<PlanVersionResponse>;
