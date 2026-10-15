using BizConnect.CommunityEvent.Application.PublicLanding;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CommunityEvent.API.Controllers;
/// <summary>Anonymous association portal (landing page): upcoming PUBLIC events and PUBLIC published articles only.</summary>
[ApiController, AllowAnonymous, Route("api/public/tenants/{tenantId:guid}/landing")]
[ResponseCache(Duration = 60, Location = ResponseCacheLocation.Any)]
public sealed class PublicLandingController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<PublicLandingContent> Get(Guid tenantId, CancellationToken ct, [FromQuery] int events = 0, [FromQuery] int articles = 0) =>
        mediator.Send(new GetPublicLandingContentQuery(tenantId, events, articles), ct);
}
