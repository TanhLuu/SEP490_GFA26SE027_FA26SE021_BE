using BizConnect.IAM.Application.Features.Authorization;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Queries.ListStaffAccounts;

public sealed class ListStaffAccountsQueryHandler(StaffAccountService staff) : IRequestHandler<ListStaffAccountsQuery, Page<AssignmentView>>
{
    public Task<Page<AssignmentView>> Handle(ListStaffAccountsQuery request, CancellationToken cancellationToken)
        => staff.ListAsync(request.Scope, request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
