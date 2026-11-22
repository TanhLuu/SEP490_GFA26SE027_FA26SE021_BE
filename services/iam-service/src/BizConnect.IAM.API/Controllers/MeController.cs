using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetMyCompanyAccess;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Accounts.Commands.ChangePassword;
using BizConnect.IAM.Application.Features.Accounts.Commands.UpdateMyProfile;
using BizConnect.IAM.Application.Features.Accounts.Queries.GetMyProfile;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMyDevice;
using BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMySession;
using BizConnect.IAM.Application.Features.Authentication.Queries.GetMyDevices;
using BizConnect.IAM.Application.Features.Authentication.Queries.GetMySessions;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetMyTenantAccess;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/accounts/me"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MeController(ICurrentAccount current, IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<AccountProfile> Profile(CancellationToken ct) => mediator.Send(new GetMyProfileQuery(current.AccountId), ct);
    [HttpGet("company-access")]
    public async Task<ActionResult<EffectivePermissions>> CompanyAccess(CancellationToken ct)
    {
        var result = await mediator.Send(new GetMyCompanyAccessQuery(), ct);
        return result is null ? NoContent() : Ok(result);
    }
    [HttpGet("tenant-access")]
    public async Task<ActionResult<EffectivePermissions>> TenantAccess(CancellationToken ct)
    {
        var result = await mediator.Send(new GetMyTenantAccessQuery(), ct);
        return result is null ? NoContent() : Ok(result);
    }
    [HttpPatch]
    public Task<AccountProfile> Update(UpdateProfileRequest request, CancellationToken ct) => mediator.Send(new UpdateMyProfileCommand(current.AccountId, request), ct);
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await mediator.Send(new ChangePasswordCommand(current.AccountId, request), ct);
        return NoContent();
    }
    [HttpGet("sessions")]
    public Task<IReadOnlyList<SessionView>> Sessions(CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new GetMySessionsQuery(current.AccountId, current.SessionId, page, pageSize), ct);
    [HttpDelete("sessions/{id:guid}")]
    public async Task<IActionResult> RevokeSession(Guid id, CancellationToken ct)
    {
        await mediator.Send(new RevokeMySessionCommand(current.AccountId, id), ct);
        return NoContent();
    }
    [HttpGet("devices")]
    public Task<IReadOnlyList<DeviceView>> Devices(CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new GetMyDevicesQuery(current.AccountId, page, pageSize), ct);
    [HttpDelete("devices/{id:guid}")]
    public async Task<IActionResult> RevokeDevice(Guid id, CancellationToken ct)
    {
        await mediator.Send(new RevokeMyDeviceCommand(current.AccountId, id), ct);
        return NoContent();
    }
}
