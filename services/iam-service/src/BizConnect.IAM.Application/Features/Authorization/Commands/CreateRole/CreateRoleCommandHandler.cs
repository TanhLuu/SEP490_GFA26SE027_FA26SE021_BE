using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.CreateRole;

/// <summary>Creates a custom role owned by one association, with its permissions in the same transaction; a missing code is
/// generated from the name, and the name must be new in the association.</summary>
public sealed class CreateRoleCommandHandler(IAuthorizationStore store, RoleActions roles, TimeProvider clock)
    : IRequestHandler<CreateRoleCommand, RoleView>
{
    public Task<RoleView> Handle(CreateRoleCommand command, CancellationToken ct) => store.TransactionAsync(async cancel =>
    {
        var request = command.Request;
        var generated = string.IsNullOrWhiteSpace(request.Code);
        var role = new Role { RoleId = Guid.NewGuid(), Code = generated ? "" : ScopeRules.RoleCode(request.Code), Name = RoleActions.Name(request.Name),
            Description = RoleActions.Description(request.Description), RoleType = RoleType.CUSTOM, OwnerScopeType = request.OwnerScopeType,
            OwnerScopeId = request.OwnerScopeId, Status = RoleStatus.ACTIVE, CreatedAt = clock.GetUtcNow(), UpdatedAt = clock.GetUtcNow(), CreatedByAccountId = roles.Actor };
        if (role.OwnerScopeType != OwnerScopeType.TENANT) throw new IamException("INVALID_ROLE_OWNER_SCOPE");
        // PLATFORM SUPER_ADMIN coverage may authorize this Tenant, but the definition still belongs to that Tenant.
        await roles.RequireAsync("iam.roles.manage", ScopeRules.Owner(role), cancel);
        if (generated) role.Code = await roles.UniqueCodeAsync(ScopeRules.RoleCodeFromName(role.Name), role, cancel);
        if (await store.RoleCodeExistsAsync(role.Code, role.OwnerScopeType, role.OwnerScopeId, cancel)) throw new IamException("ROLE_CODE_ALREADY_EXISTS", ErrorKind.Conflict);
        await roles.RequireUniqueNameAsync(role, role.Name, cancel);
        var codes = request.PermissionCodes is { Count: > 0 } requested
            ? await GrantableAsync(requested, role, cancel) : [];
        store.Add(role);
        roles.Event("CustomRoleCreated", "Role", role.RoleId, new { role.RoleId, role.Code, role.OwnerScopeType, role.OwnerScopeId, ActorId = roles.Actor });
        if (codes.Length == 0) return ScopeRules.View(role);
        await store.ReplacePermissionsAsync(role, codes, roles.Actor, clock.GetUtcNow(), cancel);
        roles.Event("RolePermissionsChanged", "Role", role.RoleId, new { role.RoleId, ActorId = roles.Actor, role.OwnerScopeType, role.OwnerScopeId, PermissionCodes = codes });
        // The permission grant is a second write of the new row, which advances its version once.
        return ScopeRules.View(role) with { Version = role.Version + 1 };
    }, ct);

    private async Task<string[]> GrantableAsync(IReadOnlyList<string> requested, Role role, CancellationToken ct)
    {
        await roles.RequireAsync("iam.role_permissions.manage", ScopeRules.Owner(role), ct);
        return await roles.PermissionCodesAsync(requested, role, ct);
    }
}
