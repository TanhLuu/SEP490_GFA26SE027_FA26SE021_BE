using System.Security.Claims;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Application.Features.MobilePush.Commands.RegisterPushDevice;
using BizConnect.Notification.Application.Features.MobilePush.Commands.RevokePushDevices;
using BizConnect.Notification.Application.Features.MobilePush.Queries.GetPushConfiguration;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.Notification.API.Controllers;

[ApiController, Route("api/notifications/me"), Authorize(Policy = "MobileBusinessPush"), RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MobilePushController(IMediator mediator) : ControllerBase
{
    private Guid Account => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private Guid? Session => Guid.TryParse(User.FindFirstValue("sid"), out var id) ? id : null;
    [HttpGet("push-configuration")]
    public async Task<object> Configuration(CancellationToken ct) => new {enabled = await mediator.Send(new GetPushConfigurationQuery(), ct)};
    [HttpPost("push-devices"), EnableRateLimiting(MobilePushRateLimit.Policy)]
    public Task<PushDeviceRegistration> Register(RegisterPushDeviceRequest request, CancellationToken ct) =>
        mediator.Send(new RegisterPushDeviceCommand(Account, request, Session), ct);
    [HttpDelete("push-devices/{deviceId:guid}")]
    public async Task<IActionResult> Revoke(Guid deviceId, CancellationToken ct)
    { await mediator.Send(new RevokePushDevicesCommand(Account, deviceId), ct); return NoContent(); }
    [HttpDelete("push-devices")]
    public async Task<IActionResult> RevokeAll(CancellationToken ct)
    { await mediator.Send(new RevokePushDevicesCommand(Account, null), ct); return NoContent(); }
}
