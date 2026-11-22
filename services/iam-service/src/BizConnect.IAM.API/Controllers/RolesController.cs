using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Commands.CreateRole;
using BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;
using BizConnect.IAM.Application.Features.Authorization.Commands.SetRoleActive;
using BizConnect.IAM.Application.Features.Authorization.Commands.UpdateRole;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetEffectivePermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetRole;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetRolePermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.ListPermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.ListRoles;
using BizConnect.IAM.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/roles"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RolesController(IMediator mediator) : ControllerBase
{
    [HttpPost, ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<RoleView>> Create(CreateRoleRequest request, CancellationToken ct)
    { var role = await mediator.Send(new CreateRoleCommand(request), ct); return CreatedAtAction(nameof(Get), new { id = role.RoleId }, role); }
    [HttpGet]
    public Task<Page<RoleView>> List([FromQuery, BindRequired] OwnerScopeType ownerScopeType, [FromQuery] Guid? ownerScopeId, CancellationToken ct, int page = 1, int pageSize = 20)
        => mediator.Send(new ListRolesQuery(ownerScopeType, ownerScopeId, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<RoleView> Get(Guid id, CancellationToken ct) => mediator.Send(new GetRoleQuery(id), ct);
    [HttpPatch("{id:guid}")]
    public Task<RoleView> Update(Guid id, UpdateRoleRequest request, CancellationToken ct) => mediator.Send(new UpdateRoleCommand(id, request), ct);
    [HttpPost("{id:guid}/deactivate")]
    public Task<RoleView> Deactivate(Guid id, VersionRequest request, CancellationToken ct) => mediator.Send(new SetRoleActiveCommand(id, request, false), ct);
    [HttpPost("{id:guid}/activate")]
    public Task<RoleView> Activate(Guid id, VersionRequest request, CancellationToken ct) => mediator.Send(new SetRoleActiveCommand(id, request, true), ct);
    [HttpGet("{id:guid}/permissions")]
    public Task<IReadOnlyList<PermissionView>> Permissions(Guid id, CancellationToken ct) => mediator.Send(new GetRolePermissionsQuery(id), ct);
    [HttpPut("{id:guid}/permissions")]
    public Task<RoleView> Permissions(Guid id, RolePermissionsRequest request, CancellationToken ct) => mediator.Send(new ReplaceRolePermissionsCommand(id, request), ct);
}

[ApiController, Authorize, Route("api/permissions"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PermissionsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PermissionView>> List([FromQuery, BindRequired] ScopeType scopeType, [FromQuery] Guid? scopeId, CancellationToken ct)
        => mediator.Send(new ListPermissionsQuery(scopeType, scopeId), ct);
}

[ApiController, Authorize, Route("api/accounts/me/permissions"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EffectivePermissionsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<EffectivePermissions> Get([FromQuery, BindRequired] ScopeType scopeType, [FromQuery] Guid? scopeId, CancellationToken ct)
        => mediator.Send(new GetEffectivePermissionsQuery(scopeType, scopeId), ct);
}
