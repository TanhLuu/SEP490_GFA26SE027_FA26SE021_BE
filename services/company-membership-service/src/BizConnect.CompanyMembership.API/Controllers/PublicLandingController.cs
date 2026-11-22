using BizConnect.CompanyMembership.Application.Features.PublicLanding;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Features.PublicLanding.Queries.GetPublicLanding;
namespace BizConnect.CompanyMembership.API.Controllers;
/// <summary>Anonymous association portal (landing page): only public offers, an aggregate count and consenting members.</summary>
[ApiController, AllowAnonymous, Route("api/public/tenants/{tenantId:guid}/landing")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicLandingController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<PublicLandingView> Get(Guid tenantId, CancellationToken ct, [FromQuery] int featuredLimit = 0) => mediator.Send(new GetPublicLandingQuery(tenantId, featuredLimit), ct);
}
