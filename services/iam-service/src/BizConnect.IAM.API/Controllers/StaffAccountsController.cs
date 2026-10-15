using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Staff.Commands.CreateStaffAccount;
using BizConnect.IAM.Application.Features.Staff.Commands.ReissueTemporaryPassword;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

/// <summary>Association Staff accounts created directly by an administrator with an emailed temporary password.</summary>
[ApiController, Authorize, Route("api/staff-accounts"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StaffAccountsController(IMediator mediator) : ControllerBase
{
    [HttpPost, ProducesResponseType(typeof(StaffAccountResult), StatusCodes.Status201Created)]
    public async Task<ActionResult<StaffAccountResult>> Create(CreateStaffAccountRequest request, CancellationToken ct)
        => StatusCode(201, await mediator.Send(new CreateStaffAccountCommand(request), ct));
    [HttpPost("{accountId:guid}/temporary-password")]
    public Task<StaffAccountResult> Reissue(Guid accountId, StaffScopeRequest request, CancellationToken ct)
        => mediator.Send(new ReissueTemporaryPasswordCommand(accountId, request), ct);
}
