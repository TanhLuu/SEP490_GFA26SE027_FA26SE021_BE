using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAvailablePlans;
public sealed record GetAvailablePlansQuery() : IQuery<IReadOnlyList<PlatformPlanListItemResponse>>;
