using MediatR;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.SaveConfiguredPlan;
public sealed record SaveConfiguredPlanCommand(PlatformPlan Plan, bool Creating, PlanConfigurationRequest Configuration, DateTimeOffset Now) : IRequest;
