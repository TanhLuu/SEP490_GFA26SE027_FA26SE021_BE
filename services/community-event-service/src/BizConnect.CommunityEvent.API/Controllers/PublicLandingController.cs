using BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicArticles;
using BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicLandingContent;
using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
/// <summary>Anonymous association portal (landing page): upcoming PUBLIC events and PUBLIC published articles only.</summary>
[ApiController, AllowAnonymous, Route("api/public/tenants/{tenantId:guid}/landing")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicLandingController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<PublicLandingContent> Get(Guid tenantId, CancellationToken ct, [FromQuery] int events = 0, [FromQuery] int articles = 0) => mediator.Send(new GetPublicLandingContentQuery(tenantId, events, articles), ct);
}

[ApiController, AllowAnonymous, Route("api/public/tenants/{tenantId:guid}/articles")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicArticlesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<BizConnect.CommunityEvent.Application.Common.PageResult<PublicArticle>> Get(Guid tenantId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 9) => mediator.Send(new GetPublicArticlesQuery(tenantId, page, pageSize), ct);
}
