using System.Security.Claims;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Push;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.Notification.API.Controllers;

[ApiController, Route("api/admin/fcm-configuration"), Authorize(Policy = NotificationAuthentication.AdminPolicy)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), RequestSizeLimit(65536)]
public sealed class FcmConfigurationController(IFcmAdministration administration) : ControllerBase
{
    [HttpGet]
    public Task<FcmConfigurationView> Get(CancellationToken ct) => administration.GetAsync(ct);
    [HttpPut]
    public Task<FcmConfigurationView> Save(SaveFcmConfiguration request, CancellationToken ct) =>
        administration.SaveAsync(request, Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), ct);
    [HttpPost("test"), EnableRateLimiting(EmailConfigurationTestRateLimit.Policy)]
    public Task<FcmConnectionResult> Test(FcmTestRequest request, CancellationToken ct) => administration.TestAsync(request.Version, ct);
}
public sealed record FcmTestRequest(long? Version);
