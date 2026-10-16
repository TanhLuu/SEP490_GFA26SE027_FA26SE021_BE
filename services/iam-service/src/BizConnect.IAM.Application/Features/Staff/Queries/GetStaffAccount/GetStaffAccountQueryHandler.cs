using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Queries.GetStaffAccount;

public sealed class GetStaffAccountQueryHandler(StaffAccountService staff) : IRequestHandler<GetStaffAccountQuery, StaffAccountDetail>
{
    public Task<StaffAccountDetail> Handle(GetStaffAccountQuery request, CancellationToken cancellationToken)
        => staff.DetailAsync(request.AccountId, request.Scope, cancellationToken);
}
