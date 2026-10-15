using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Commands.CreateStaffAccount;

public sealed class CreateStaffAccountCommandHandler(StaffAccountService staff) : IRequestHandler<CreateStaffAccountCommand, StaffAccountResult>
{
    public Task<StaffAccountResult> Handle(CreateStaffAccountCommand request, CancellationToken cancellationToken)
        => staff.CreateAsync(request.Request, cancellationToken);
}
