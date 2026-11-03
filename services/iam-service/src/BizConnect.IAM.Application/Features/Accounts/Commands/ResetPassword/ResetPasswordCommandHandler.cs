using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ResetPassword;

public sealed class ResetPasswordCommandHandler(IAccountLifecycleStore store, ISecureTokenService tokens, PasswordPolicy policy,
    AccountActions actions, TimeProvider time) : IRequestHandler<ResetPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ResetPasswordCommand command, CancellationToken ct)
    {
        var request = command.Request;
        AccountValidation.Token(request.Token);
        policy.Validate(request.NewPassword);
        var hash = tokens.Hash(request.Token);
        await store.TransactionAsync(async cancel =>
        {
            var token = await store.FindTokenAsync(hash, AccountActionTokenPurpose.PASSWORD_RESET, cancel)
                ?? throw new IamException("INVALID_ACTION_TOKEN");
            var account = await store.LockAccountAsync(token.AccountId, cancel);
            var now = time.GetUtcNow();
            if (account is null || !AccountActions.CanChangeCredential(account) || account.EmailVerifiedAt is null)
                throw new IamException("INVALID_ACTION_TOKEN");
            if (!await store.ConsumeAsync(hash, AccountActionTokenPurpose.PASSWORD_RESET, now, cancel))
                throw new IamException("INVALID_ACTION_TOKEN");
            await actions.ReplacePasswordAsync(account, request.NewPassword, "PasswordResetCompleted", now, cancel);
            return true;
        }, ct);
        return Unit.Value;
    }
}
