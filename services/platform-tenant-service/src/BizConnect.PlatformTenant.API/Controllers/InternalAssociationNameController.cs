using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetAssociationColors;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
/// <summary>Public display name of an ACTIVE association, for the text of a membership invitation (Company service only).</summary>
[ApiController, Route("api/internal/associations/{tenantId:guid}/name")]
[Authorize(AuthenticationSchemes = CompanyQuotaAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalAssociationNameController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid tenantId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || User.FindFirst("tenant_id")?.Value != tenantId.ToString("D"))
            return Forbid(CompanyQuotaAuthentication.SchemeName);
        var association = await mediator.Send(new GetAssociationColorsQuery(tenantId), ct);
        return Ok(new { association.TenantId, association.DisplayName });
    }
}
