using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.CreateRole;

/// <summary>Creates a custom role owned by one association; a missing code is generated from the name.</summary>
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
        store.Add(role);
        roles.Event("CustomRoleCreated", "Role", role.RoleId, new { role.RoleId, role.Code, role.OwnerScopeType, role.OwnerScopeId, ActorId = roles.Actor });
        return ScopeRules.View(role);
    }, ct);
}
