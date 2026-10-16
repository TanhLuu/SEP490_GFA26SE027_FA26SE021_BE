using BizConnect.IAM.Application.Features.Authorization;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ReinstateStaff;

public sealed class ReinstateStaffCommandHandler(StaffAccountService staff) : IRequestHandler<ReinstateStaffCommand, AssignmentView>
{
    public Task<AssignmentView> Handle(ReinstateStaffCommand request, CancellationToken cancellationToken)
        => staff.ReinstateAsync(request.AccountId, request.Request, cancellationToken);
}
