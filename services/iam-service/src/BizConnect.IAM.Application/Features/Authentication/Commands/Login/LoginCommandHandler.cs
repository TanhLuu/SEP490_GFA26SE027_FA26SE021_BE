using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.Login;

public sealed class LoginCommandHandler(AuthenticationService authentication) : IRequestHandler<LoginCommand, LoginResult>
{
    public Task<LoginResult> Handle(LoginCommand request, CancellationToken cancellationToken)
        => authentication.LoginAsync(request.Request, request.IpAddress, cancellationToken);
}
