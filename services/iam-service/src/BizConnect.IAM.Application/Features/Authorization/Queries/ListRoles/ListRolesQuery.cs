using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.ListRoles;

public sealed record ListRolesQuery(OwnerScopeType OwnerScopeType, Guid? OwnerScopeId, int PageNumber, int PageSize) : IQuery<Page<RoleView>>;
