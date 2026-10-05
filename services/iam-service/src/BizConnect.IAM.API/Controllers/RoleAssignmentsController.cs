using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/role-assignments"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RoleAssignmentsController(RoleManagementService roles) : ControllerBase
{
    [HttpPost, ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<AssignmentView>> Grant(GrantRoleRequest request, CancellationToken ct)
        => StatusCode(201, await roles.GrantAsync(request, ct));
    [HttpGet]
    public Task<Page<AssignmentView>> List([FromQuery, BindRequired] ScopeType scopeType, [FromQuery] Guid? scopeId, CancellationToken ct,
        Guid? accountId = null, Guid? roleId = null, RoleAssignmentStatus? status = null, int page = 1, int pageSize = 20)
        => roles.AssignmentsAsync(new(scopeType, scopeId), accountId, roleId, status, page, pageSize, ct);
    [HttpPost("{id:guid}/revoke")]
    public Task<AssignmentView> Revoke(Guid id, RevokeRoleRequest request, CancellationToken ct) => roles.RevokeAsync(id, request, ct);
}
