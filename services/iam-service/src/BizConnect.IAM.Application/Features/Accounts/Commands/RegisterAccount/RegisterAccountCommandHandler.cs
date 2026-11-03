using BizConnect.IAM.Domain.Rules;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;

public sealed class RegisterAccountCommandHandler(IAccountLifecycleStore store, IPasswordHasher passwords, ISecureTokenService tokens,
    PasswordPolicy policy, AccountActions actions, TimeProvider time) : IRequestHandler<RegisterAccountCommand, RegisteredAccount>
{
    public async Task<RegisteredAccount> Handle(RegisterAccountCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var email = AccountValidation.Email(request.Email);
        var profile = AccountValidation.Profile(request.DisplayName, request.Phone);
        policy.Validate(request.Password);
        if (await store.FindByEmailAsync(email, ct) is not null)
            throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
        var hash = passwords.HashPassword(request.Password);
        var token = tokens.Generate();
        var now = time.GetUtcNow();
        var account = new Account
        {
            AccountId = Guid.NewGuid(), Email = email, DisplayName = profile.DisplayName, Phone = profile.Phone,
            Status = AccountStatus.PENDING_VERIFICATION, CreationSource = AccountCreationSource.SELF_REGISTRATION,
            CreatedAt = now, UpdatedAt = now, StatusChangedAt = now
        };
        var result = await store.TransactionAsync(async cancel =>
        {
            // A friendly precheck; the PostgreSQL unique expression index remains authoritative.
            if (await store.FindByEmailAsync(email, cancel) is not null)
                throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
            store.AddRegistration(account,
                new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
                new PasswordCredential
                {
                    AccountId = account.AccountId, PasswordHash = hash, Algorithm = passwords.Algorithm,
                    PasswordChangedAt = now, CredentialVersion = 1, MustChangePassword = false
                });
            actions.AddToken(account.AccountId, AccountActionTokenPurpose.EMAIL_VERIFICATION, token.Hash, now);
            actions.Event("AccountRegistered", account.AccountId, now);
            return new RegisteredAccount(account.AccountId, account.Email, account.DisplayName, account.Status.Canonical().ToString());
        }, ct);
        await actions.DeliverAsync(account, AccountActionTokenPurpose.EMAIL_VERIFICATION, token.RawToken,
            now + actions.Lifetime(AccountActionTokenPurpose.EMAIL_VERIFICATION), ct);
        return result;
    }
}
