using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController, Route("api/admin/platform/system-health")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SystemHealthController(ISystemHealthReader health) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SystemHealth>> Get(CancellationToken ct)
    {
        try { return Ok(await health.ReadAsync(ct)); }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        { return Problem(statusCode: 503, title: "Chưa đọc được số liệu giám sát. Vui lòng thử lại."); }
    }
}
