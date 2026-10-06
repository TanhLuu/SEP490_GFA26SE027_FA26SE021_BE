using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ResendVerification;

public sealed class ResendVerificationCommandHandler(AccountLifecycleService accounts) : IRequestHandler<ResendVerificationCommand, Unit>
{
    public async Task<Unit> Handle(ResendVerificationCommand request, CancellationToken cancellationToken)
    {
        await accounts.ResendVerificationAsync(request.Request.Email, cancellationToken);
        return Unit.Value;
    }
}
