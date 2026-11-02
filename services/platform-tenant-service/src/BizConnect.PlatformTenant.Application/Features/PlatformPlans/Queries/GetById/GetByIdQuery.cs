using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.Application.Features.PlatformPlans.Queries.GetById;
public sealed record GetByIdQuery(Guid PlanId) : IQuery<PlatformPlanDetailResponse>;
