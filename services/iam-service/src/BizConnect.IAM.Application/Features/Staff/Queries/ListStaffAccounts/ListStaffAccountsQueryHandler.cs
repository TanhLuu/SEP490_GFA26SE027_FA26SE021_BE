using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Queries.ListStaffAccounts;

/// <summary>One row per person who holds or held a role in the scope: their newest assignment, current Staff first.
/// <c>Search</c> matches the name or the e-mail; <c>RoleId</c> the role of that newest assignment.</summary>
public sealed class ListStaffAccountsQueryHandler(IAuthorizationStore transactions, StaffActions staff)
    : IRequestHandler<ListStaffAccountsQuery, Page<AssignmentView>>
{
    public async Task<Page<AssignmentView>> Handle(ListStaffAccountsQuery request, CancellationToken ct)
    {
        var (status, page, size) = (request.Status, request.PageNumber, request.PageSize);
        ScopeRules.Pagination(page, size);
        if (status.HasValue && !Enum.IsDefined(status.Value)) throw new IamException("INVALID_ASSIGNMENT_STATUS");
        if (request.Search?.Length > 320) throw new IamException("INVALID_ACCOUNT_FILTER");
        var scope = await staff.RequireReadAsync(request.Scope, ct);
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim().ToLowerInvariant();
        return await transactions.AssignmentsAsync(scope, null, request.RoleId, status, page, size, ct, latestPerAccount: true, search);
    }
}
