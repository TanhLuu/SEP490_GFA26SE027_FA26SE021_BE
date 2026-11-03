using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendationsOverview;

public sealed record GetNeedRecommendationsOverviewQuery(Guid CompanyId, Guid TenantId, int Page = 1, int PageSize = 10, int PerNeed = 3)
    : IQuery<PagedResult<NeedRecommendationsSummary>>;
