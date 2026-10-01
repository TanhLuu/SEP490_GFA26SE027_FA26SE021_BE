using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/roles"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RolesController(RoleManagementService roles) : ControllerBase
{
    [HttpPost, ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<RoleView>> Create(CreateRoleRequest request, CancellationToken ct)
    { var role = await roles.CreateAsync(request, ct); return CreatedAtAction(nameof(Get), new { id = role.RoleId }, role); }
    [HttpGet]
    public Task<Page<RoleView>> List([FromQuery, BindRequired] OwnerScopeType ownerScopeType, [FromQuery] Guid? ownerScopeId, CancellationToken ct, int page = 1, int pageSize = 20)
        => roles.ListAsync(ownerScopeType, ownerScopeId, page, pageSize, ct);
    [HttpGet("{id:guid}")]
    public Task<RoleView> Get(Guid id, CancellationToken ct) => roles.GetAsync(id, ct);
    [HttpPatch("{id:guid}")]
    public Task<RoleView> Update(Guid id, UpdateRoleRequest request, CancellationToken ct) => roles.UpdateAsync(id, request, ct);
    [HttpPost("{id:guid}/deactivate")]
    public Task<RoleView> Deactivate(Guid id, VersionRequest request, CancellationToken ct) => roles.SetActiveAsync(id, request, false, ct);
    [HttpPost("{id:guid}/activate")]
    public Task<RoleView> Activate(Guid id, VersionRequest request, CancellationToken ct) => roles.SetActiveAsync(id, request, true, ct);
    [HttpGet("{id:guid}/permissions")]
    public Task<IReadOnlyList<PermissionView>> Permissions(Guid id, CancellationToken ct) => roles.GetRolePermissionsAsync(id, ct);
    [HttpPut("{id:guid}/permissions")]
    public Task<RoleView> Permissions(Guid id, RolePermissionsRequest request, CancellationToken ct) => roles.ReplacePermissionsAsync(id, request, ct);
}

[ApiController, Authorize, Route("api/permissions"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PermissionsController(RoleManagementService roles) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PermissionView>> List([FromQuery, BindRequired] ScopeType scopeType, [FromQuery] Guid? scopeId, CancellationToken ct)
        => roles.PermissionsAsync(new(scopeType, scopeId), ct);
}

[ApiController, Authorize, Route("api/accounts/me/permissions"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EffectivePermissionsController(RoleManagementService roles) : ControllerBase
{
    [HttpGet]
    public Task<EffectivePermissions> Get([FromQuery, BindRequired] ScopeType scopeType, [FromQuery] Guid? scopeId, CancellationToken ct)
        => roles.EffectiveAsync(new(scopeType, scopeId), ct);
}
