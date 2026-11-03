using BizConnect.IAM.Domain.Rules;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.UpdateMyProfile;

public sealed class UpdateMyProfileCommandHandler(IAccountLifecycleStore store, AccountActions actions, TimeProvider time)
    : IRequestHandler<UpdateMyProfileCommand, AccountProfile>
{
    public Task<AccountProfile> Handle(UpdateMyProfileCommand command, CancellationToken ct)
    {
        var fields = AccountValidation.Profile(command.Request.DisplayName, command.Request.Phone);
        return store.TransactionAsync(async cancel =>
        {
            var account = await store.LockAccountAsync(command.AccountId, cancel)
                ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            if (account.Status.Canonical() is AccountStatus.SUSPENDED or AccountStatus.DEACTIVATED)
                throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            account.DisplayName = fields.DisplayName;
            account.Phone = fields.Phone;
            account.UpdatedAt = time.GetUtcNow();
            return await actions.ProfileAsync(account, cancel);
        }, ct);
    }
}
