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

    /// <summary>P95 and 5xx rate per service over 1h, 24h or 7d, with the thresholds drawn on the charts.</summary>
    [HttpGet("history")]
    public async Task<ActionResult<SystemHealthHistory>> History([FromQuery] string range = "24h", CancellationToken ct = default)
    {
        try { return Ok(await health.HistoryAsync(range, ct)); }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        { return Problem(statusCode: 503, title: "Chưa đọc được số liệu giám sát. Vui lòng thử lại."); }
    }
}
