using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class AccountOnboardingTests
{
    [Theory]
    [InlineData(AccountCreationSource.SELF_REGISTRATION, false, "BUSINESS_OWNER")]
    [InlineData(AccountCreationSource.INVITATION, true, "ASSOCIATION_ADMIN")]
    [InlineData(AccountCreationSource.INVITATION, false, null)]
    [InlineData(AccountCreationSource.BOOTSTRAP, false, null)]
    public async Task Profile_identifies_onboarding_from_trusted_creation_without_granting_permissions(
        AccountCreationSource source, bool provisioned, string? expected)
    {
        var account = new Account { AccountId = Guid.NewGuid(), Email = "person@example.test",
            DisplayName = "Person", CreationSource = source, Status = AccountStatus.ACTIVE };
        var store = new ProfileStore(account, provisioned);
        // This read-only use case must not reach password, token, delivery or write dependencies.
        var service = new AccountLifecycleService(store, null!, null!, null!, null!, null!, TimeProvider.System);
        var profile = await service.GetMyProfileAsync(account.AccountId);
        Assert.Equal(expected, profile.OnboardingRole);
        Assert.Equal(account.AccountId, profile.AccountId);
        Assert.Equal("ACTIVE", profile.Status);
        Assert.Equal(source == AccountCreationSource.INVITATION ? 1 : 0, store.EvidenceReads);
    }

    private sealed class ProfileStore(Account account, bool provisioned) : IAccountLifecycleStore
    {
        public int EvidenceReads { get; private set; }
        private static Exception Unexpected() => new InvalidOperationException("Profile must never write or grant permissions.");
        public Task<Account?> FindAccountAsync(Guid id, CancellationToken ct)
            => Task.FromResult<Account?>(id == account.AccountId ? account : null);
        public Task<bool> WasProvisionedAsAssociationAdministratorAsync(Guid id, CancellationToken ct)
        { Assert.Equal(account.AccountId, id); EvidenceReads++; return Task.FromResult(provisioned); }
        public Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => throw Unexpected();
        public Task<Account?> FindByEmailAsync(string email, CancellationToken ct) => throw Unexpected();
        public Task<Account?> LockAccountAsync(Guid id, CancellationToken ct) => throw Unexpected();
        public Task<PasswordCredential?> CredentialAsync(Guid id, CancellationToken ct) => throw Unexpected();
        public Task<AccountSecurityState?> SecurityAsync(Guid id, CancellationToken ct) => throw Unexpected();
        public Task<AccountActionToken?> FindTokenAsync(byte[] hash, AccountActionTokenPurpose purpose, CancellationToken ct) => throw Unexpected();
        public Task<bool> ConsumeAsync(byte[] hash, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct) => throw Unexpected();
        public Task InvalidateAsync(Guid id, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct) => throw Unexpected();
        public Task<bool> RecentlyIssuedAsync(Guid id, AccountActionTokenPurpose purpose, DateTimeOffset since, CancellationToken ct) => throw Unexpected();
        public Task RevokeSessionsAsync(Guid id, string reason, DateTimeOffset now, CancellationToken ct) => throw Unexpected();
        public void AddRegistration(Account value, AccountSecurityState state, PasswordCredential credential) => throw Unexpected();
        public void AddToken(AccountActionToken token) => throw Unexpected();
        public void AddEvent(OutboxMessage message) => throw Unexpected();
    }
}
