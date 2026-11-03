using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.Logout;

public sealed class LogoutCommandHandler(SessionActions sessions) : IRequestHandler<LogoutCommand, Unit>
{
    public async Task<Unit> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        await sessions.RevokeAsync(request.AccountId, request.SessionId, null, "LOGOUT", cancellationToken);
        return Unit.Value;
    }
}
