
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegalBadge;

using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>Anonymous badge on an association's public pages: verified or not, and since when (no documents or reasons).</summary>
[ApiController]
[Route("api/public/associations/{tenantId:guid}/legal-badge")]
[AllowAnonymous]
[ResponseCache(Duration = 60, Location = ResponseCacheLocation.Any)]
public sealed class PublicAssociationLegalBadgeController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<AssociationLegalBadge> Get(Guid tenantId, CancellationToken ct) => await mediator.Send(new GetAssociationLegalBadgeQuery(tenantId), ct);
}
