using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Staff.Commands.ReinstateStaff;
using BizConnect.IAM.Application.Features.Staff.Commands.CreateStaffAccount;
using BizConnect.IAM.Application.Features.Staff.Commands.ReissueTemporaryPassword;
using BizConnect.IAM.Application.Features.Staff.Queries.GetStaffAccount;
using BizConnect.IAM.Application.Features.Staff.Queries.ListStaffAccounts;
using BizConnect.IAM.Domain.Enums;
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
    /// <summary>One row per Staff member (newest role in the scope), current Staff first.</summary>
    [HttpGet]
    public Task<Page<AssignmentView>> List([FromQuery] StaffScopeRequest scope, CancellationToken ct,
        [FromQuery] RoleAssignmentStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new ListStaffAccountsQuery(scope, status, page, pageSize), ct);
    [HttpPost("{accountId:guid}/reinstate")]
    public Task<AssignmentView> Reinstate(Guid accountId, ReinstateStaffRequest request, CancellationToken ct)
        => mediator.Send(new ReinstateStaffCommand(accountId, request), ct);
    [HttpGet("{accountId:guid}")]
    public Task<StaffAccountDetail> Get(Guid accountId, [FromQuery] StaffScopeRequest scope, CancellationToken ct)
        => mediator.Send(new GetStaffAccountQuery(accountId, scope), ct);
    [HttpPost("{accountId:guid}/temporary-password")]
    public Task<StaffAccountResult> Reissue(Guid accountId, StaffScopeRequest request, CancellationToken ct)
        => mediator.Send(new ReissueTemporaryPasswordCommand(accountId, request), ct);
}
