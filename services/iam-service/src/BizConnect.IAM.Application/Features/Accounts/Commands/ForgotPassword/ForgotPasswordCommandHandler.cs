using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ForgotPassword;

public sealed class ForgotPasswordCommandHandler(AccountLifecycleService accounts) : IRequestHandler<ForgotPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        await accounts.ForgotPasswordAsync(request.Request.Email, cancellationToken);
        return Unit.Value;
    }
}
