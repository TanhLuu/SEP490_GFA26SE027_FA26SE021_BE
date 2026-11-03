using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAvailablePlan;
public sealed record GetAvailablePlanQuery(Guid PlanId) : IQuery<PlatformPlanDetailResponse>;
