using BizConnect.PlatformTenant.Application.PlatformCatalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController, Route("api/internal/package-capabilities/tenants/{tenantId:guid}/{code}")]
[Authorize(AuthenticationSchemes = "CommunityLookup,B2BLookup,InsightsRead")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalPackageCapabilitiesController(IPackageCapabilityReader reader) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PackageCapability>> Get(Guid tenantId, string code, CancellationToken ct)
    {
        var service = User.FindFirst("sub")?.Value;
        var boundTenant = User.FindFirst("tenant_id")?.Value ?? User.FindFirst("insights.read.tenant")?.Value;
        string[] allowed = service switch
        {
            "community-event-service" => ["EVENT_CREATION", "SURVEYS", "VOTING", "AI_ACCESS"],
            "b2b-networking-service" => ["B2B_NETWORKING"],
            "insights-audit-service" => ["ADVANCED_ANALYTICS", "REPORT_EXPORT", "AI_ACCESS", "B2B_NETWORKING", "EVENT_CREATION", "SURVEYS", "VOTING"],
            _ => []
        };
        if (tenantId == Guid.Empty || boundTenant != tenantId.ToString("D") || !allowed.Contains(code, StringComparer.Ordinal))
            return StatusCode(403);
        return Ok(await reader.ReadAsync(tenantId, code, ct));
    }
}
