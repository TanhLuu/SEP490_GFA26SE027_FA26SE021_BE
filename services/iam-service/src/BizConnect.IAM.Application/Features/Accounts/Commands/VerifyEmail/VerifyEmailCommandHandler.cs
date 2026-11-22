using System.Text.RegularExpressions;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.VerifyEmail;

/// <summary>
/// Consumes the emailed 6-digit code together with the PENDING_VERIFICATION → ACTIVE transition. A wrong code is
/// counted on the live code; after <see cref="AccountActions.VerificationCodeAttempts"/> wrong codes it stops working
/// and a new one must be requested. Unknown addresses and wrong codes give the same answer.
/// </summary>
public sealed partial class VerifyEmailCommandHandler(IAccountLifecycleStore store, AccountActions actions, TimeProvider time)
    : IRequestHandler<VerifyEmailCommand, Unit>
{
    [GeneratedRegex("^[0-9]{6}$")]
    private static partial Regex SixDigits();

    public async Task<Unit> Handle(VerifyEmailCommand command, CancellationToken ct)
    {
        var code = (command.Request.Code ?? "").Trim();
        string email;
        try { email = AccountValidation.Email(command.Request.Email); }
        catch (IamException) { throw new IamException("INVALID_VERIFICATION_CODE"); }
        if (!SixDigits().IsMatch(code)) throw new IamException("INVALID_VERIFICATION_CODE");
        var found = await store.FindByEmailAsync(email, ct) ?? throw new IamException("INVALID_VERIFICATION_CODE");
        var hash = actions.VerificationHash(found.AccountId, code);
        var outcome = await store.TransactionAsync(async cancel =>
        {
            var account = await store.LockAccountAsync(found.AccountId, cancel);
            var now = time.GetUtcNow();
            if (account is null || account.Status != AccountStatus.PENDING_VERIFICATION || account.EmailVerifiedAt is not null)
                return "INVALID_VERIFICATION_CODE";
            if (!await store.ConsumeAsync(hash, AccountActionTokenPurpose.EMAIL_VERIFICATION, now, cancel))
            {
                // Committed with the transaction (no exception inside), so the count survives the error answer.
                var locked = await store.RecordFailedCodeAsync(account.AccountId, AccountActionTokenPurpose.EMAIL_VERIFICATION,
                    AccountActions.VerificationCodeAttempts, now, cancel);
                return locked ? "VERIFICATION_CODE_LOCKED" : "INVALID_VERIFICATION_CODE";
            }
            account.EmailVerifiedAt = now;
            account.Status = AccountStatus.ACTIVE;
            account.StatusChangedAt = account.UpdatedAt = now;
            actions.Event("AccountEmailVerified", account.AccountId, now);
            return null;
        }, ct);
        if (outcome is not null) throw new IamException(outcome);
        return Unit.Value;
    }
}
