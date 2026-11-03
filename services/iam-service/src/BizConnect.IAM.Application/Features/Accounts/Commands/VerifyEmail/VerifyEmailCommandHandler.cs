using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.VerifyEmail;

/// <summary>Consumes the verification token together with the PENDING_VERIFICATION → ACTIVE transition.</summary>
public sealed class VerifyEmailCommandHandler(IAccountLifecycleStore store, ISecureTokenService tokens, AccountActions actions, TimeProvider time)
    : IRequestHandler<VerifyEmailCommand, Unit>
{
    public async Task<Unit> Handle(VerifyEmailCommand command, CancellationToken ct)
    {
        var rawToken = command.Request.Token;
        AccountValidation.Token(rawToken);
        var hash = tokens.Hash(rawToken);
        await store.TransactionAsync(async cancel =>
        {
            var token = await store.FindTokenAsync(hash, AccountActionTokenPurpose.EMAIL_VERIFICATION, cancel)
                ?? throw new IamException("INVALID_ACTION_TOKEN");
            var account = await store.LockAccountAsync(token.AccountId, cancel);
            var now = time.GetUtcNow();
            if (account is null || account.Status != AccountStatus.PENDING_VERIFICATION ||
                account.EmailVerifiedAt is not null)
                throw new IamException("INVALID_ACTION_TOKEN");
            if (!await store.ConsumeAsync(hash, AccountActionTokenPurpose.EMAIL_VERIFICATION, now, cancel))
                throw new IamException("INVALID_ACTION_TOKEN");
            account.EmailVerifiedAt = now;
            account.Status = AccountStatus.ACTIVE;
            account.StatusChangedAt = account.UpdatedAt = now;
            actions.Event("AccountEmailVerified", account.AccountId, now);
            return true;
        }, ct);
        return Unit.Value;
    }
}
