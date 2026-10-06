using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.RefreshSession;

public sealed class RefreshSessionCommandHandler(AuthenticationService authentication) : IRequestHandler<RefreshSessionCommand, TokenPair>
{
    public Task<TokenPair> Handle(RefreshSessionCommand request, CancellationToken cancellationToken)
        => authentication.RefreshAsync(request.Request.RefreshToken, cancellationToken);
}
