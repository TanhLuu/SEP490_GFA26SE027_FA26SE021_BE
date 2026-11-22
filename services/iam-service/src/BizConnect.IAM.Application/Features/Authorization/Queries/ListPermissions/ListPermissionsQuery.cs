using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.ListPermissions;

public sealed record ListPermissionsQuery(ScopeType ScopeType, Guid? ScopeId) : IQuery<IReadOnlyList<PermissionView>>;
