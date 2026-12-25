using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ResetSuperAdminMfa;

/// <summary>Nobody stands above a Super Admin, so server access replaces an administrator's approval. The password is kept:
/// signing in still needs it, and enrollment of a new factor is mandatory before any session.</summary>
public sealed class ResetSuperAdminMfaCommandHandler(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    IProvisioningLookups lookups, MfaResetActions reset, TimeProvider clock) : IRequestHandler<ResetSuperAdminMfaCommand, Unit>
{
    public async Task<Unit> Handle(ResetSuperAdminMfaCommand command, CancellationToken ct)
    {
        var email = AccountValidation.Email(command.Email);
        await transactions.TransactionAsync(async cancel =>
        {
            var found = await accounts.FindByEmailAsync(email, cancel);
            // One answer for unknown and ordinary accounts: this command never touches anyone but a Super Admin.
            if (found is null || !await lookups.HoldsSuperAdminAsync(found.AccountId, cancel))
                throw new IamException("SUPER_ADMIN_NOT_FOUND", ErrorKind.NotFound);
            var account = await accounts.LockAccountAsync(found.AccountId, cancel) ?? throw new IamException("SUPER_ADMIN_NOT_FOUND", ErrorKind.NotFound);
            var now = clock.GetUtcNow();
            await reset.RemoveFactorAsync(account, now, cancel);
            accounts.AddEvent(new OutboxMessage
            {
                EventId = Guid.NewGuid(), EventType = MfaResetActions.EventType, AggregateType = "Account", AggregateId = account.AccountId,
                PayloadVersion = 1, OccurredAt = now,
                Payload = JsonSerializer.SerializeToDocument(new { targetAccountId = account.AccountId, action = MfaResetActions.EventType,
                    reason = "Lệnh trên máy chủ", change = new { mfaEnabled = false }, occurredAt = now })
            });
            return true;
        }, ct);
        return Unit.Value;
    }
}
