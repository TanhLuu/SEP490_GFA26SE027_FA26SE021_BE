using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Route("api/internal/package-capabilities/tenants/{tenantId:guid}/{code}")]
[Authorize(AuthenticationSchemes = "CommunityLookup,B2BLookup,InsightsRead")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalPackageCapabilitiesController(MediatR.IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PackageCapability>> Get(Guid tenantId, string code, CancellationToken ct)
    {
        var service = User.FindFirst("sub")?.Value;
        var boundTenant = User.FindFirst("tenant_id")?.Value ?? User.FindFirst("insights.read.tenant")?.Value;
        var result = await mediator.Send(new Application.Features.PlatformCatalog.Queries.GetPackageCapability.GetPackageCapabilityQuery(tenantId, code, service, boundTenant), ct);
        return result is null ? StatusCode(403) : Ok(result);
    }
}
