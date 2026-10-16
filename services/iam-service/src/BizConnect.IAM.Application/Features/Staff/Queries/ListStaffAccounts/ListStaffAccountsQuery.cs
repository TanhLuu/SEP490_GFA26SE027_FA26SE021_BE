using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Staff.Queries.ListStaffAccounts;

public sealed record ListStaffAccountsQuery(StaffScopeRequest Scope, RoleAssignmentStatus? Status, int PageNumber, int PageSize) : IQuery<Page<AssignmentView>>;
