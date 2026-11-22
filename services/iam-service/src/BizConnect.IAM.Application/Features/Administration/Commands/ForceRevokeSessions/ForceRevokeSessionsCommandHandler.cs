using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ForceRevokeSessions;

public sealed class ForceRevokeSessionsCommandHandler(IAuthorizationStore transactions, IAccountAdministrationStore store,
    IAccountLifecycleStore accounts, AdminAccountActions admin, TimeProvider clock)
    : IRequestHandler<ForceRevokeSessionsCommand, ForceRevokeResult>
{
    public Task<ForceRevokeResult> Handle(ForceRevokeSessionsCommand command, CancellationToken ct) => transactions.TransactionAsync(async cancel =>
    {
        var id = command.AccountId;
        await admin.RequireAsync("iam.sessions.force_revoke", cancel); var reason = AccountAdministrationRules.Reason(command.Request.Reason);
        _ = await accounts.LockAccountAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        var now = clock.GetUtcNow(); var count = await store.ActiveSessionsAsync(id, now, cancel);
        await accounts.RevokeSessionsAsync(id, now, cancel);
        admin.Event("AccountSessionsForceRevoked", id, reason, new { revokedSessionCount = count }, now);
        return new ForceRevokeResult(id, count, now);
    }, ct);
}
