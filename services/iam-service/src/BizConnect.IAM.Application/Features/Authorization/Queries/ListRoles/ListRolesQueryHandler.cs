using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.ListRoles;

public sealed class ListRolesQueryHandler(IAuthorizationStore store, RoleActions roles) : IRequestHandler<ListRolesQuery, Page<RoleView>>
{
    public async Task<Page<RoleView>> Handle(ListRolesQuery request, CancellationToken ct)
    {
        var (type, id, page, size) = (request.OwnerScopeType, request.OwnerScopeId, request.PageNumber, request.PageSize);
        ScopeRules.Pagination(page, size);
        if (type == OwnerScopeType.COMPANY) throw new IamException("INVALID_ROLE_OWNER_SCOPE");
        await roles.RequireAsync("iam.roles.read", RoleActions.Owner(type, id), ct);
        return await store.RolesAsync(type, id, page, size, ct);
    }
}
