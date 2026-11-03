using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.LogoutAll;

public sealed class LogoutAllCommandHandler(SessionActions sessions) : IRequestHandler<LogoutAllCommand, Unit>
{
    public async Task<Unit> Handle(LogoutAllCommand request, CancellationToken cancellationToken)
    {
        await sessions.RevokeAsync(request.AccountId, null, null, "LOGOUT_ALL", cancellationToken);
        return Unit.Value;
    }
}
