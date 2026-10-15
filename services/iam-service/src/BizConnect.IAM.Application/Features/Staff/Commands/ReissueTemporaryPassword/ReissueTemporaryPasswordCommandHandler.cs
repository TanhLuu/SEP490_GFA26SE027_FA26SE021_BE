using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ReissueTemporaryPassword;

public sealed class ReissueTemporaryPasswordCommandHandler(StaffAccountService staff) : IRequestHandler<ReissueTemporaryPasswordCommand, StaffAccountResult>
{
    public Task<StaffAccountResult> Handle(ReissueTemporaryPasswordCommand request, CancellationToken cancellationToken)
        => staff.ReissueTemporaryPasswordAsync(request.AccountId, request.Request, cancellationToken);
}
