using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.ListPermissions;

/// <summary>The whole catalog for platform scope; elsewhere only active permissions a custom role may carry there.</summary>
public sealed class ListPermissionsQueryHandler(IAuthorizationStore store, RoleActions roles)
    : IRequestHandler<ListPermissionsQuery, IReadOnlyList<PermissionView>>
{
    public async Task<IReadOnlyList<PermissionView>> Handle(ListPermissionsQuery request, CancellationToken ct)
    {
        var scope = new Scope(request.ScopeType, request.ScopeId);
        await roles.RequireAsync("iam.permissions.read", scope, ct);
        var permissions = await store.PermissionsAsync(ct);
        if (scope.Type == ScopeType.PLATFORM) return permissions;
        return permissions.Where(p => p.Status == "ACTIVE" && ScopeRules.CustomDelegable(p) && p.AllowedScopes.Contains(scope.Type)).ToArray();
    }
}
