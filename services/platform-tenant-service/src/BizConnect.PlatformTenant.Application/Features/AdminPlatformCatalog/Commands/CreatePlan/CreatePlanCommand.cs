using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreatePlan;

public sealed record CreatePlanCommand(
    CreatePlatformPlanRequest Request) : ICommand<PlatformPlanResponse>;
