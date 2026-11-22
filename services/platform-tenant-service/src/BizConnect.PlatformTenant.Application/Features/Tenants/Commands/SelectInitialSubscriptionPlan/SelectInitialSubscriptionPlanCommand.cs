using MediatR;


namespace BizConnect.PlatformTenant.Application.Features.Tenants.Commands.SelectInitialSubscriptionPlan;
public sealed record SelectInitialSubscriptionPlanCommand(Guid RegistrationId, Guid PlanVersionId) : IRequest<Guid>;
