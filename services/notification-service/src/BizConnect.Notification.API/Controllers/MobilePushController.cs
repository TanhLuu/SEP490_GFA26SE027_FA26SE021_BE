using System.Security.Claims;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Push;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.Notification.API.Controllers;

[ApiController, Route("api/notifications/me"), Authorize(Policy = "MobileBusinessPush"), RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MobilePushController(IMobilePushDeviceStore devices, IFcmRuntimeConfigurationSource configuration) : ControllerBase
{
    private Guid Account => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet("push-configuration")]
    public async Task<object> Configuration(CancellationToken ct) => new {enabled = (await configuration.GetStateAsync(ct)).Enabled};
    [HttpPost("push-devices"), EnableRateLimiting(MobilePushRateLimit.Policy)]
    public async Task<PushDeviceRegistration> Register(RegisterPushDeviceRequest request, CancellationToken ct)
    {
        if (!(await configuration.GetStateAsync(ct)).Enabled) throw new AdminFault(503, "MOBILE_PUSH_DISABLED");
        return await devices.RegisterAsync(Account, request, ct);
    }
    [HttpDelete("push-devices/{deviceId:guid}")]
    public async Task<IActionResult> Revoke(Guid deviceId, CancellationToken ct)
    { await devices.RevokeAsync(Account, deviceId, ct); return NoContent(); }
    [HttpDelete("push-devices")]
    public async Task<IActionResult> RevokeAll(CancellationToken ct)
    { await devices.RevokeAsync(Account, null, ct); return NoContent(); }
}
