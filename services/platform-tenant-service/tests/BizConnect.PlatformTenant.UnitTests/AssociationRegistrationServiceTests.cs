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
    public async Task CreateDraft_WhenIamVerificationIsUnavailable_ThrowsServiceUnavailable()
    {
        var service = CreateService(new IamAccountStatusResult(
            AccountId,
            VerificationAvailable: false,
            Exists: false,
            IsActive: false,
            IsVerified: false,
            IsUsable: false));

        await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            service.CreateDraftAsync(NewRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task CreateDraft_WhenAccountIdDoesNotMatch_IsRejected()
    {
        var service = CreateService(EligibleAccount() with { AccountId = Guid.NewGuid() });

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.CreateDraftAsync(NewRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task Submit_WithVerifiedEligibleAccount_Succeeds()
    {
        var (service, repository) = await CreateDraftForSubmitAsync(EligibleAccount());

        var result = await service.SubmitAsync(repository.Registration!.AssociationRegistrationId, CancellationToken.None);

        Assert.Equal(AssociationRegistrationStatus.SUBMITTED, result.Status);
        Assert.Equal(AssociationRegistrationStatus.SUBMITTED, result.History.Last().ToStatus);
        Assert.Equal(2, repository.SaveCount);
    }

    [Fact]
    public async Task Submit_WhenIamVerificationIsUnavailable_ThrowsWithoutChangingDraft()
    {
        var (service, repository) = await CreateDraftForSubmitAsync(
            EligibleAccount() with { VerificationAvailable = false });
        var draft = repository.Registration!;
        var history = draft.History.ToArray();
        var updatedAt = draft.UpdatedAt;
        var version = draft.Version;

        await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            service.SubmitAsync(draft.AssociationRegistrationId, CancellationToken.None));

        Assert.Equal(AssociationRegistrationStatus.DRAFT, draft.Status);
        Assert.Equal(history, draft.History.ToArray());
        Assert.Equal(updatedAt, draft.UpdatedAt);
        Assert.Equal(version, draft.Version);
        Assert.Null(draft.SubmittedAt);
        Assert.Equal(1, repository.SaveCount);
    }

    [Theory]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    public async Task Submit_WhenAccountBecomesIneligible_IsRejected(
        bool exists, bool active, bool verified, bool usable)
    {
        var (service, repository) = await CreateDraftForSubmitAsync(
            new IamAccountStatusResult(AccountId, true, exists, active, verified, usable));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.SubmitAsync(repository.Registration!.AssociationRegistrationId, CancellationToken.None));

        Assert.Equal(AssociationRegistrationStatus.DRAFT, repository.Registration!.Status);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Submit_WhenAccountIdDoesNotMatch_IsRejected()
    {
        var (service, repository) = await CreateDraftForSubmitAsync(
            EligibleAccount() with { AccountId = Guid.NewGuid() });

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.SubmitAsync(repository.Registration!.AssociationRegistrationId, CancellationToken.None));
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

    private static IamAccountStatusResult EligibleAccount() =>
        new(AccountId, true, true, true, true, true);

    private static async Task<(AssociationRegistrationService Service, InMemoryRegistrationRepository Repository)>
        CreateDraftForSubmitAsync(IamAccountStatusResult submitStatus)
    {
        var repository = new InMemoryRegistrationRepository();
        var plan = PlatformPlan.Create("ELIGIBILITY", "Eligibility", null, CatalogStatus.ACTIVE, DateTimeOffset.UtcNow);
        var planVersion = PlanVersion.Create(plan.PlanId, 1, 100m, "VND", BillingPeriod.MONTHLY,
            DateTimeOffset.UtcNow.AddDays(-1), null, DateTimeOffset.UtcNow, [], []);
        // Hydrate the navigation normally populated by EF, without changing domain setters.
        typeof(PlanVersion).GetProperty(nameof(PlanVersion.Plan))!.SetValue(planVersion, plan);
        repository.PlanVersion = planVersion;
        var iam = new StubIamAccountService(EligibleAccount());
        var service = new AssociationRegistrationService(repository, iam,
            new TestCurrentAccount(AccountId), TimeProvider.System);
        await service.CreateDraftAsync(NewRequest() with { RequestedPlanVersionId = planVersion.PlanVersionId }, CancellationToken.None);
        iam.Status = submitStatus;
        return (service, repository);
    }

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
        public IamAccountStatusResult Status { get; set; } = status;

        public Task<IamAccountStatusResult> GetAccountStatusAsync(
            Guid accountId,
            CancellationToken cancellationToken) => Task.FromResult(Status);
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

        public AssociationRegistration? Registration => _registration;

        public PlanVersion? PlanVersion { get; set; }

        public int SaveCount { get; private set; }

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

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task<AssociationRegistration?> GetOwnedForUpdateAsync(
            Guid registrationId,
            Guid accountId,
            CancellationToken cancellationToken) =>
            Task.FromResult(_registration?.SubmittedByAccountId == accountId
                && _registration.AssociationRegistrationId == registrationId ? _registration : null);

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
            Task.FromResult(PlanVersion?.PlanVersionId == planVersionId ? PlanVersion : null);

        public void RemoveDocument(AssociationRegistrationDocument document) =>
            throw new NotSupportedException();
    }
}
