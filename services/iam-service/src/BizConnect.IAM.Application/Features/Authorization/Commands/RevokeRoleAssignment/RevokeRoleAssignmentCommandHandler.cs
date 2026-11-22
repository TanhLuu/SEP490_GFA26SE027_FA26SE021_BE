using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.RevokeRoleAssignment;

/// <summary>Revokes a custom role assignment; an assignment the caller may not read is reported as not found.</summary>
public sealed class RevokeRoleAssignmentCommandHandler(IAuthorizationStore store, RoleActions roles, ScopeRules rules, TimeProvider clock)
    : IRequestHandler<RevokeRoleAssignmentCommand, AssignmentView>
{
    public Task<AssignmentView> Handle(RevokeRoleAssignmentCommand command, CancellationToken ct) => store.TransactionAsync(async cancel =>
    {
        var (id, request) = (command.AssignmentId, command.Request);
        var assignment = await store.AssignmentAsync(id, cancel) ?? throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
        var scope = new Scope(assignment.TargetScopeType, assignment.TargetScopeId);
        await roles.RequireAsync("iam.role_assignments.read", scope, cancel, true);
        await rules.RequireAssociationAdminAsync(store, roles.Actor, scope, clock.GetUtcNow(), cancel, true);
        await roles.RequireAsync("iam.role_assignments.manage", scope, cancel);
        await roles.RequireRoleAsync(assignment.RoleId, "iam.role_assignments.manage", cancel);
        ScopeRules.Version(assignment.Version, request.Version);
        if (assignment.Status == RoleAssignmentStatus.REVOKED) return ScopeRules.View(assignment);
        assignment.Status = RoleAssignmentStatus.REVOKED; assignment.RevokedAt = clock.GetUtcNow();
        assignment.RevokedByAccountId = roles.Actor; assignment.RevokeReason = RoleActions.Reason(request.Reason);
        roles.Event("RoleAssignmentRevoked", "AccountRoleAssignment", id, new { assignment.AssignmentId, assignment.AccountId, assignment.RoleId, assignment.TargetScopeType, assignment.TargetScopeId, ActorId = roles.Actor, assignment.RevokeReason });
        return ScopeRules.View(assignment) with { Version = assignment.Version + 1 };
    }, ct);
}
