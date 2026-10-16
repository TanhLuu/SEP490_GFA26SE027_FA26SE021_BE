using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Commands.RevokeRoleAssignment;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

/// <summary>Revoking a Staff member's role. Roles are given through api/staff-accounts (create, reinstate).</summary>
[ApiController, Authorize, Route("api/role-assignments"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RoleAssignmentsController(IMediator mediator) : ControllerBase
{
    [HttpPost("{id:guid}/revoke")]
    public Task<AssignmentView> Revoke(Guid id, RevokeRoleRequest request, CancellationToken ct) => mediator.Send(new RevokeRoleAssignmentCommand(id, request), ct);
}
