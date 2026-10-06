using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ChangePassword;

public sealed class ChangePasswordCommandHandler(AccountLifecycleService accounts) : IRequestHandler<ChangePasswordCommand, Unit>
{
    public async Task<Unit> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        await accounts.ChangePasswordAsync(request.AccountId, request.Request, cancellationToken);
        return Unit.Value;
    }
}
