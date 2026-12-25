using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Staff.Commands.ChangeStaffRole;
using BizConnect.IAM.Application.Features.Staff.Commands.ReinstateStaff;
using BizConnect.IAM.Application.Features.Staff.Commands.UpdateStaffEmail;
using BizConnect.IAM.Application.Features.Staff.Commands.CreateStaffAccount;
using BizConnect.IAM.Application.Features.Staff.Commands.ReissueTemporaryPassword;
using BizConnect.IAM.Application.Features.Staff.Commands.ResetStaffMfa;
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
    /// <summary>One row per Staff member (newest role in the scope), current Staff first; <c>search</c> matches the name or e-mail.</summary>
    [HttpGet]
    public Task<Page<AssignmentView>> List([FromQuery] StaffScopeRequest scope, CancellationToken ct,
        [FromQuery] RoleAssignmentStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] Guid? roleId = null, [FromQuery] string? search = null)
        => mediator.Send(new ListStaffAccountsQuery(scope, status, page, pageSize, roleId, search), ct);
    [HttpPost("{accountId:guid}/reinstate")]
    public Task<AssignmentView> Reinstate(Guid accountId, ReinstateStaffRequest request, CancellationToken ct)
        => mediator.Send(new ReinstateStaffCommand(accountId, request), ct);
    [HttpGet("{accountId:guid}")]
    public Task<StaffAccountDetail> Get(Guid accountId, [FromQuery] StaffScopeRequest scope, CancellationToken ct)
        => mediator.Send(new GetStaffAccountQuery(accountId, scope), ct);
    /// <summary>Moves the Staff member to another role; the old one ends as the new one starts.</summary>
    [HttpPut("{accountId:guid}/role")]
    public Task<AssignmentView> ChangeRole(Guid accountId, ChangeStaffRoleRequest request, CancellationToken ct)
        => mediator.Send(new ChangeStaffRoleCommand(accountId, request), ct);
    /// <summary>Corrects the e-mail before the first sign-in and sends a new temporary password to it.</summary>
    [HttpPut("{accountId:guid}/email")]
    public Task<StaffAccountResult> UpdateEmail(Guid accountId, UpdateStaffEmailRequest request, CancellationToken ct)
        => mediator.Send(new UpdateStaffEmailCommand(accountId, request), ct);
    [HttpPost("{accountId:guid}/temporary-password")]
    public Task<StaffAccountResult> Reissue(Guid accountId, StaffScopeRequest request, CancellationToken ct)
        => mediator.Send(new ReissueTemporaryPasswordCommand(accountId, request), ct);
    /// <summary>For Staff who lost both the authenticator app and the recovery codes; a temporary password goes to their current e-mail.</summary>
    [HttpPost("{accountId:guid}/mfa/reset")]
    public Task<StaffAccountResult> ResetMfa(Guid accountId, ResetStaffMfaRequest request, CancellationToken ct)
        => mediator.Send(new ResetStaffMfaCommand(accountId, request), ct);
}
