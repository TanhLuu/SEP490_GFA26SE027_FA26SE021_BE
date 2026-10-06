using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;

public sealed class RegisterAccountCommandHandler(AccountLifecycleService accounts) : IRequestHandler<RegisterAccountCommand, RegisteredAccount>
{
    public Task<RegisteredAccount> Handle(RegisterAccountCommand request, CancellationToken cancellationToken)
        => accounts.RegisterAsync(request.Request, cancellationToken);
}
