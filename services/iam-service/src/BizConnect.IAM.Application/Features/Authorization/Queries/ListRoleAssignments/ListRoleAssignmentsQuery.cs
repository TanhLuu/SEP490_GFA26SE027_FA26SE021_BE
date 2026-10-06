using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.ListRoleAssignments;

public sealed record ListRoleAssignmentsQuery(ScopeType ScopeType, Guid? ScopeId, Guid? AccountId, Guid? RoleId, RoleAssignmentStatus? Status, int PageNumber, int PageSize) : IQuery<Page<AssignmentView>>;
