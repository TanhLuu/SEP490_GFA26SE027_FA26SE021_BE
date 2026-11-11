using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetRecommendedPosts;

public sealed record GetRecommendedPostsQuery(Guid CompanyId, Guid TenantId, int Page = 1, int PageSize = 20, Guid? ProductCategoryId = null)
    : IQuery<PagedResult<RecommendedPostView>>;
