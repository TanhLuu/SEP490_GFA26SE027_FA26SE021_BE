using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ChangePassword;

// The controller supplies AccountId from the validated current-account context, never from the request body.
public sealed class ChangePasswordCommandHandler(IAccountLifecycleStore store, IPasswordHasher passwords, PasswordPolicy policy,
    AccountActions actions, TimeProvider time) : IRequestHandler<ChangePasswordCommand, Unit>
{
    public async Task<Unit> Handle(ChangePasswordCommand command, CancellationToken ct)
    {
        var request = command.Request;
        policy.ValidateVerificationInput(request.CurrentPassword);
        policy.Validate(request.NewPassword);
        await store.TransactionAsync(async cancel =>
        {
            var account = await store.LockAccountAsync(command.AccountId, cancel)
                ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            if (!AccountActions.CanChangeCredential(account)) throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            var credential = await store.CredentialAsync(command.AccountId, cancel)
                ?? throw new IamException("CURRENT_PASSWORD_INVALID");
            if (passwords.Verify(credential.PasswordHash, request.CurrentPassword) == PasswordVerification.Failed)
                throw new IamException("CURRENT_PASSWORD_INVALID");
            if (passwords.Verify(credential.PasswordHash, request.NewPassword) != PasswordVerification.Failed)
                throw new IamException("PASSWORD_UNCHANGED");
            await actions.ReplacePasswordAsync(account, request.NewPassword, "PasswordChanged", time.GetUtcNow(), cancel);
            return true;
        }, ct);
        return Unit.Value;
    }
}
