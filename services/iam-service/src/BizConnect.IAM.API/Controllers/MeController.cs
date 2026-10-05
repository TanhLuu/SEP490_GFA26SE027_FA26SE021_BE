using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/accounts/me"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MeController(ICurrentAccount current, AccountLifecycleService accounts, AuthenticationService authentication) : ControllerBase
{
    [HttpGet]
    public Task<AccountProfile> Profile(CancellationToken ct) => accounts.GetMyProfileAsync(current.AccountId, ct);
    [HttpPatch]
    public Task<AccountProfile> Update(UpdateProfileRequest request, CancellationToken ct) => accounts.UpdateMyProfileAsync(current.AccountId, request, ct);
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await accounts.ChangePasswordAsync(current.AccountId, request, ct);
        return NoContent();
    }
    [HttpGet("sessions")]
    public Task<IReadOnlyList<SessionView>> Sessions(CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => authentication.SessionsAsync(current.AccountId, current.SessionId, ct, page, pageSize);
    [HttpDelete("sessions/{id:guid}")]
    public async Task<IActionResult> RevokeSession(Guid id, CancellationToken ct)
    {
        await authentication.RevokeSessionAsync(current.AccountId, id, ct);
        return NoContent();
    }
    [HttpGet("devices")]
    public Task<IReadOnlyList<DeviceView>> Devices(CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => authentication.DevicesAsync(current.AccountId, ct, page, pageSize);
    [HttpDelete("devices/{id:guid}")]
    public async Task<IActionResult> RevokeDevice(Guid id, CancellationToken ct)
    {
        await authentication.RevokeDeviceAsync(current.AccountId, id, ct);
        return NoContent();
    }
}
