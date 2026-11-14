using MediatR;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.CreateArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.UpdateArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.ArchiveArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DuplicateArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticles;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticle;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}/articles")]
public sealed class ArticlesController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(ArticleResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<ArticleResponse>> Create(Guid tenantId, ArticleWriteRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new CreateArticleCommand(tenantId, request), ct);
        return CreatedAtAction(nameof(Get), new { tenantId, articleId = result.ArticleId }, result);
    }

    [HttpGet]
    public Task<PageResult<ArticleSummary>> List(Guid tenantId, [FromQuery] ContentQuery query, CancellationToken ct) => sender.Send(new GetArticlesQuery(tenantId, query), ct);
    [HttpGet("{articleId:guid}")]
    public Task<ArticleResponse> Get(Guid tenantId, Guid articleId, CancellationToken ct) => sender.Send(new GetArticleQuery(tenantId, articleId), ct);
    [HttpPut("{articleId:guid}")]
    public Task<ArticleResponse> Update(Guid tenantId, Guid articleId, ArticleUpdateRequest request, CancellationToken ct) => sender.Send(new UpdateArticleCommand(tenantId, articleId, request), ct);
    [HttpPost("{articleId:guid}/publish")]
    public Task<ArticleResponse> Publish(Guid tenantId, Guid articleId, ArticleTransitionRequest request, CancellationToken ct) => sender.Send(new PublishArticleCommand(tenantId, articleId, request.Version, request.NotifyMembers), ct);
    /// <summary>A new draft copied from the article, to publish edited content as a new article.</summary>
    [HttpPost("{articleId:guid}/duplicate")]
    [ProducesResponseType(typeof(ArticleResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<ArticleResponse>> Duplicate(Guid tenantId, Guid articleId, CancellationToken ct)
    {
        var result = await sender.Send(new DuplicateArticleCommand(tenantId, articleId), ct);
        return CreatedAtAction(nameof(Get), new { tenantId, articleId = result.ArticleId }, result);
    }
    [HttpPost("{articleId:guid}/archive")]
    public Task<ArticleResponse> Archive(Guid tenantId, Guid articleId, ArticleTransitionRequest request, CancellationToken ct) => sender.Send(new ArchiveArticleCommand(tenantId, articleId, request.Version), ct);
}
