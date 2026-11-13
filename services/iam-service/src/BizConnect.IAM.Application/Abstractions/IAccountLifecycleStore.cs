using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Abstractions;

// Feature-focused operations. All writes are used inside TransactionAsync.
/// <summary>Local account unit of work: credentials, tokens, security state and Outbox events commit or roll back together.</summary>
/// <remarks>LockAccountAsync serializes password changes, failed-attempt counters, refresh and MFA transitions.</remarks>
public interface IAccountLifecycleStore
{
    Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);
    Task<Account?> FindByEmailAsync(string email, CancellationToken ct);
    Task<Account?> FindAccountAsync(Guid accountId, CancellationToken ct);
    Task<bool> WasProvisionedAsAssociationAdministratorAsync(Guid accountId, CancellationToken ct);
    Task<Account?> LockAccountAsync(Guid accountId, CancellationToken ct);
    Task<PasswordCredential?> CredentialAsync(Guid accountId, CancellationToken ct);
    Task<AccountSecurityState?> SecurityAsync(Guid accountId, CancellationToken ct);
    Task<AccountActionToken?> FindTokenAsync(byte[] hash, AccountActionTokenPurpose purpose, CancellationToken ct);
    Task<bool> ConsumeAsync(byte[] hash, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct);
    Task InvalidateAsync(Guid accountId, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct);
    /// <summary>Counts a wrong code on the account's live token; true when that token reached the limit and was invalidated.</summary>
    Task<bool> RecordFailedCodeAsync(Guid accountId, AccountActionTokenPurpose purpose, int limit, DateTimeOffset now, CancellationToken ct);
    Task<bool> RecentlyIssuedAsync(Guid accountId, AccountActionTokenPurpose purpose, DateTimeOffset since, CancellationToken ct);
    Task RevokeSessionsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
    void AddRegistration(Account account, AccountSecurityState state, PasswordCredential credential);
    void AddToken(AccountActionToken token);
    void AddEvent(OutboxMessage message);
}
