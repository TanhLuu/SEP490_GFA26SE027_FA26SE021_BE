using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ResetPassword;

public sealed class ResetPasswordCommandHandler(AccountLifecycleService accounts) : IRequestHandler<ResetPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        await accounts.ResetPasswordAsync(request.Request, cancellationToken);
        return Unit.Value;
    }
}
