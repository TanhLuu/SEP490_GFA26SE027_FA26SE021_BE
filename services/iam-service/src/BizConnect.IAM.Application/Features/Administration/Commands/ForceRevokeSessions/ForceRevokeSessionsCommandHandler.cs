using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ForceRevokeSessions;

public sealed class ForceRevokeSessionsCommandHandler(AccountAdministrationService accounts) : IRequestHandler<ForceRevokeSessionsCommand, ForceRevokeResult>
{
    public Task<ForceRevokeResult> Handle(ForceRevokeSessionsCommand request, CancellationToken cancellationToken)
        => accounts.ForceRevokeAsync(request.AccountId, request.Request, cancellationToken);
}
