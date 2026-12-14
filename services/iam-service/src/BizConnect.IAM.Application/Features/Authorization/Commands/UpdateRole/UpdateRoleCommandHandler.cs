using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.UpdateRole;

public sealed class UpdateRoleCommandHandler(IAuthorizationStore store, RoleActions roles, TimeProvider clock)
    : IRequestHandler<UpdateRoleCommand, RoleView>
{
    public Task<RoleView> Handle(UpdateRoleCommand command, CancellationToken ct) => store.TransactionAsync(async cancel =>
    {
        var (id, request) = (command.RoleId, command.Request);
        var role = await roles.RequireRoleAsync(id, "iam.roles.manage", cancel);
        ScopeRules.Version(role.Version, request.Version);
        var (name, description) = (RoleActions.Name(request.Name), RoleActions.Description(request.Description));
        await roles.RequireUniqueNameAsync(role, name, cancel);
        role.Name = name; role.Description = description;
        store.Touch(role, clock.GetUtcNow());
        roles.Event("CustomRoleUpdated", "Role", id, new { RoleId = id, ActorId = roles.Actor, role.OwnerScopeType, role.OwnerScopeId });
        return ScopeRules.View(role) with { Version = role.Version + 1 };
    }, ct);
}
