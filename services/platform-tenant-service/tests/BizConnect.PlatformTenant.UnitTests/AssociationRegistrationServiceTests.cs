using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class AssociationRegistrationServiceTests
{
    private static readonly Guid AccountId = Guid.NewGuid();

    [Fact]
    public async Task CreateDraft_WithVerifiedEligibleAccount_Succeeds()
    {
        var service = CreateService(new IamAccountStatusResult(
            AccountId,
            VerificationAvailable: true,
            Exists: true,
            IsActive: true,
            IsVerified: true,
            IsUsable: true));

        var result = await service.CreateDraftAsync(NewRequest(), CancellationToken.None);

        Assert.Equal(AccountId, result.SubmittedByAccountId);
        Assert.Equal(AssociationRegistrationStatus.DRAFT, result.Status);
    }

    [Theory]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    public async Task CreateDraft_WithIneligibleIamAccount_IsRejected(
        bool exists,
        bool active,
        bool verified,
        bool usable)
    {
        var service = CreateService(new IamAccountStatusResult(
            AccountId,
            VerificationAvailable: true,
            Exists: exists,
            IsActive: active,
            IsVerified: verified,
            IsUsable: usable));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.CreateDraftAsync(NewRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task CreateDraft_WhenIamVerificationIsUnavailable_UsesAuthenticatedIdentityFallback()
    {
        var service = CreateService(new IamAccountStatusResult(
            AccountId,
            VerificationAvailable: false,
            Exists: false,
            IsActive: false,
            IsVerified: false,
            IsUsable: false));

        var result = await service.CreateDraftAsync(NewRequest(), CancellationToken.None);

        Assert.Equal(AssociationRegistrationStatus.DRAFT, result.Status);
    }

    [Fact]
    public async Task CreateDraft_WhenIamClientIsUnavailable_FailsClosed()
    {
        var service = new AssociationRegistrationService(
            new InMemoryRegistrationRepository(),
            new UnavailableIamAccountService(),
            new TestCurrentAccount(AccountId),
            TimeProvider.System);

        await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            service.CreateDraftAsync(NewRequest(), CancellationToken.None));
    }

    private static AssociationRegistrationService CreateService(IamAccountStatusResult status) =>
        new(
            new InMemoryRegistrationRepository(),
            new StubIamAccountService(status),
            new TestCurrentAccount(AccountId),
            TimeProvider.System);

    private static CreateAssociationRegistrationRequest NewRequest() =>
        new(
            "Example Association",
            "EXAMPLE",
            "contact@example.com",
            null,
            null,
            "Nguyen Van A",
            "representative@example.com",
            null);

    private sealed class StubIamAccountService(IamAccountStatusResult status) : IIamAccountService
    {
        public Task<IamAccountStatusResult> GetAccountStatusAsync(
            Guid accountId,
            CancellationToken cancellationToken) => Task.FromResult(status);
    }

    private sealed class UnavailableIamAccountService : IIamAccountService
    {
        public Task<IamAccountStatusResult> GetAccountStatusAsync(
            Guid accountId,
            CancellationToken cancellationToken) =>
            throw new ServiceUnavailableException("IAM is unavailable.");
    }

    private sealed class TestCurrentAccount(Guid accountId) : ICurrentAccount
    {
        public bool IsAuthenticated => true;

        public Guid? AccountId => accountId;

        public Guid? TenantId => null;

        public IReadOnlyCollection<string> Roles => [];

        public IReadOnlyCollection<string> Permissions => [];

        public bool IsSuperAdmin => false;

        public bool HasPermission(string permission) => false;
    }

    private sealed class InMemoryRegistrationRepository : IAssociationRegistrationRepository
    {
        private AssociationRegistration? _registration;

        public Task AddAsync(
            AssociationRegistration registration,
            CancellationToken cancellationToken)
        {
            _registration = registration;
            return Task.CompletedTask;
        }

        public Task<AssociationRegistration?> GetOwnedDetailsAsync(
            Guid registrationId,
            Guid accountId,
            CancellationToken cancellationToken) =>
            Task.FromResult(_registration);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<AssociationRegistration?> GetOwnedForUpdateAsync(
            Guid registrationId,
            Guid accountId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<AssociationRegistration?> GetForUpdateAsync(
            Guid registrationId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<AssociationRegistration?> GetDetailsAsync(
            Guid registrationId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<AssociationRegistration>> GetMineAsync(
            Guid accountId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<(IReadOnlyList<AssociationRegistration> Items, int TotalCount)> GetPageAsync(
            AssociationRegistrationStatus? status,
            DateTimeOffset? submittedFrom,
            DateTimeOffset? submittedTo,
            int page,
            int pageSize,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PlanVersion?> GetPlanVersionWithPlanAsync(
            Guid planVersionId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void RemoveDocument(AssociationRegistrationDocument document) =>
            throw new NotSupportedException();
    }
}
