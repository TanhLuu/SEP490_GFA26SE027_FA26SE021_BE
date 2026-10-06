using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.Logout;

public sealed class LogoutCommandHandler(AuthenticationService authentication) : IRequestHandler<LogoutCommand, Unit>
{
    public async Task<Unit> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        await authentication.LogoutAsync(request.AccountId, request.SessionId, cancellationToken);
        return Unit.Value;
    }
}
