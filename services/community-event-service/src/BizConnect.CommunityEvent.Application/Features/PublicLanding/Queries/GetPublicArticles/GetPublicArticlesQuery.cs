using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicArticles;
public sealed record GetPublicArticlesQuery(Guid TenantId, int Page = 1, int PageSize = 9) : IRequest<PageResult<PublicArticle>>;
