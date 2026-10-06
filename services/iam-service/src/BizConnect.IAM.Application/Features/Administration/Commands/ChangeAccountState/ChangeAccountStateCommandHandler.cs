using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;

public sealed class ChangeAccountStateCommandHandler(AccountAdministrationService accounts) : IRequestHandler<ChangeAccountStateCommand, AdminAccountView>
{
    public Task<AdminAccountView> Handle(ChangeAccountStateCommand request, CancellationToken cancellationToken)
        => accounts.ChangeStateAsync(request.AccountId, request.Action, request.Request, cancellationToken);
}
