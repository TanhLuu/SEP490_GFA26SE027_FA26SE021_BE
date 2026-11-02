using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Authorize, Route("api/associations/{tenantId:guid}/availability")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationAvailabilityController(MediatR.IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid tenantId, CancellationToken ct)
    {
        var result = await mediator.Send(new Application.Features.TenantAvailability.Queries.GetAvailability.GetAvailabilityQuery(tenantId), ct);
        return result is null ? NotFound() : Ok(result);
    }
}
