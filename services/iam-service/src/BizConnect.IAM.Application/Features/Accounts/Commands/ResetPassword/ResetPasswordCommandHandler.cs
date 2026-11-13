using System.Text.RegularExpressions;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ResetPassword;

/// <summary>
/// Replaces the password with the 6-digit code emailed by "forgot password" (the same email also links to the Web
/// form with the code filled in). A wrong code is counted on the live code; after
/// <see cref="AccountActions.VerificationCodeAttempts"/> wrong codes it stops working and a new one must be requested.
/// </summary>
public sealed partial class ResetPasswordCommandHandler(IAccountLifecycleStore store, PasswordPolicy policy,
    AccountActions actions, TimeProvider time) : IRequestHandler<ResetPasswordCommand, Unit>
{
    [GeneratedRegex("^[0-9]{6}$")]
    private static partial Regex SixDigits();

    public async Task<Unit> Handle(ResetPasswordCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var code = (request.Code ?? "").Trim();
        string email;
        try { email = AccountValidation.Email(request.Email); }
        catch (IamException) { throw new IamException("INVALID_VERIFICATION_CODE"); }
        if (!SixDigits().IsMatch(code)) throw new IamException("INVALID_VERIFICATION_CODE");
        // An unacceptable new password is answered before the code is tried, so it costs no attempt.
        policy.Validate(request.NewPassword);
        var found = await store.FindByEmailAsync(email, ct) ?? throw new IamException("INVALID_VERIFICATION_CODE");
        var hash = actions.VerificationHash(found.AccountId, code);
        var outcome = await store.TransactionAsync(async cancel =>
        {
            var account = await store.LockAccountAsync(found.AccountId, cancel);
            var now = time.GetUtcNow();
            if (account is null || !AccountActions.CanChangeCredential(account) || account.EmailVerifiedAt is null)
                return "INVALID_VERIFICATION_CODE";
            if (!await store.ConsumeAsync(hash, AccountActionTokenPurpose.PASSWORD_RESET, now, cancel))
            {
                // Committed with the transaction (no exception inside), so the count survives the error answer.
                var locked = await store.RecordFailedCodeAsync(account.AccountId, AccountActionTokenPurpose.PASSWORD_RESET,
                    AccountActions.VerificationCodeAttempts, now, cancel);
                return locked ? "VERIFICATION_CODE_LOCKED" : "INVALID_VERIFICATION_CODE";
            }
            await actions.ReplacePasswordAsync(account, request.NewPassword, "PasswordResetCompleted", now, cancel);
            return null;
        }, ct);
        if (outcome is not null) throw new IamException(outcome);
        return Unit.Value;
    }
}
