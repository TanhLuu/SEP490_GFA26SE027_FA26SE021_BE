using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.LogoutAll;

public sealed class LogoutAllCommandHandler(AuthenticationService authentication) : IRequestHandler<LogoutAllCommand, Unit>
{
    public async Task<Unit> Handle(LogoutAllCommand request, CancellationToken cancellationToken)
    {
        await authentication.LogoutAllAsync(request.AccountId, cancellationToken);
        return Unit.Value;
    }
}
