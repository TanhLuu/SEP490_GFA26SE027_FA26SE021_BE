using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.SelectInitialPlan;
public sealed record SelectInitialPlanCommand(Guid RegistrationId, Guid PlanVersionId) : IRequest<Guid>;
