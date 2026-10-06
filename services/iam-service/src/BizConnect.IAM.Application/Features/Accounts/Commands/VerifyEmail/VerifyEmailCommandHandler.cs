using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.VerifyEmail;

public sealed class VerifyEmailCommandHandler(AccountLifecycleService accounts) : IRequestHandler<VerifyEmailCommand, Unit>
{
    public async Task<Unit> Handle(VerifyEmailCommand request, CancellationToken cancellationToken)
    {
        await accounts.VerifyEmailAsync(request.Request.Token, cancellationToken);
        return Unit.Value;
    }
}
