using MediatR;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticles;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticle;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
// Explicit consumer surface. PUBLIC follows the existing authenticated-access policy.
[ApiController]
[Route("api/tenants/{tenantId:guid}/content/feed")]
public sealed class ContentFeedController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PageResult<ArticleSummary>> List(Guid tenantId, [FromQuery] ContentQuery query, CancellationToken ct) => sender.Send(new GetAvailableArticlesQuery(tenantId, query), ct);
    [HttpGet("{articleId:guid}")]
    public Task<ArticleResponse> Get(Guid tenantId, Guid articleId, CancellationToken ct) => sender.Send(new GetAvailableArticleQuery(tenantId, articleId), ct);
}
