using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.SetRoleActive;

public sealed class SetRoleActiveCommandHandler(IAuthorizationStore store, RoleActions roles, TimeProvider clock)
    : IRequestHandler<SetRoleActiveCommand, RoleView>
{
    public Task<RoleView> Handle(SetRoleActiveCommand command, CancellationToken ct) => store.TransactionAsync(async cancel =>
    {
        var (id, active) = (command.RoleId, command.Active);
        var role = await roles.RequireRoleAsync(id, "iam.roles.manage", cancel);
        ScopeRules.Version(role.Version, command.Request.Version);
        // Reactivation delegates all permissions again; do not allow restoration of stronger authority.
        if (active) await roles.ValidateDelegationAsync(await store.RolePermissionsAsync(id, cancel), ScopeRules.Owner(role), cancel);
        // A stopped role grants nothing, so its holders would keep an "active" assignment with no access: move them first.
        else if (await store.ActiveHoldersAsync(id, clock.GetUtcNow(), cancel) > 0) throw new IamException("ROLE_IN_USE", ErrorKind.Conflict);
        role.Status = active ? RoleStatus.ACTIVE : RoleStatus.INACTIVE; store.Touch(role, clock.GetUtcNow());
        roles.Event(active ? "CustomRoleActivated" : "CustomRoleDeactivated", "Role", id, new { RoleId = id, ActorId = roles.Actor, role.OwnerScopeType, role.OwnerScopeId });
        return ScopeRules.View(role) with { Version = role.Version + 1 };
    }, ct);
}
