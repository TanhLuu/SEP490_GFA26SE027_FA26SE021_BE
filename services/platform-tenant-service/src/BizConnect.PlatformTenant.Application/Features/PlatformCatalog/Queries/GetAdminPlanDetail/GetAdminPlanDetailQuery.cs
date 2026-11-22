using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAdminPlanDetail;
public sealed record GetAdminPlanDetailQuery(Guid PlanId) : IRequest<PlatformPlanDetailResponse>;
