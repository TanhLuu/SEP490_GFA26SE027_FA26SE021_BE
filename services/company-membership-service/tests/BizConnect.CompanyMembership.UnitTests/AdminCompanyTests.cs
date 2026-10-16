using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class AdminCompanyTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NonSuperAdminIsDeniedBeforeAnyStoreRead(bool list)
    {
        var store = new Store();
        var service = new CompanyProfileService(store, new Actor(false), TimeProvider.System);
        var error = await Assert.ThrowsAsync<BusinessException>(async () =>
        {
            if (list) await service.AdminListAsync(null, null, 1, 20, default);
            else await service.AdminGetAsync(Guid.NewGuid(), default);
        });
        Assert.Equal(403, error.Status);
        Assert.Equal(0, store.Reads);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingOrUnverifiedCompanyIsNotExposed(bool exists)
    {
        var store = new Store(); var id = Guid.NewGuid();
        if (exists) store.Rows.Add(new Company { CompanyId = id, Status = CompanyStatus.PENDING_VERIFICATION });
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service(store).AdminGetAsync(id, default));
        Assert.Equal(404, error.Status); Assert.Equal("COMPANY_NOT_FOUND", error.Code);
        Assert.Equal(1, store.Reads);
    }
    [Fact]
    public async Task DetailUsesLatestApprovedRegistrationAndOrdersOnlyThisCompanyMemberships()
    {
        var store = new Store(); var id = Guid.NewGuid(); var other = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var approved = new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = id,
            Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = now.AddDays(-1) };
        var recent = new Membership { MembershipId = Guid.NewGuid(), CompanyId = id, CreatedAt = now };
        var older = new Membership { MembershipId = Guid.NewGuid(), CompanyId = id, CreatedAt = now.AddDays(-5) };
        store.Rows.AddRange([
            new Company { CompanyId = id, Email = "contact@example.test", VerifiedAt = now, Status = CompanyStatus.SUSPENDED },
            new BusinessRegistration { CompanyId = id, Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = now.AddDays(-10) },
            approved,
            new BusinessRegistration { CompanyId = id, Status = BusinessRegistrationStatus.REJECTED, ReviewedAt = now },
            new BusinessRegistration { CompanyId = other, Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = now },
            older, recent, new Membership { CompanyId = other, CreatedAt = now.AddDays(1) }
        ]);
        var detail = await Service(store).AdminGetAsync(id, default);
        Assert.Equal(approved.RegistrationId, detail.RegistrationId);
        Assert.Equal(new[] { recent.MembershipId, older.MembershipId }, detail.Memberships.Select(x => x.MembershipId));
        Assert.Equal("contact@example.test", detail.Profile.Company.Email);
        Assert.Equal(CompanyStatus.SUSPENDED, detail.Profile.Company.Status);
    }
    [Fact]
    public async Task VerifiedCompanyWithoutRegistrationOrMembershipsStillHasDetail()
    {
        var store = new Store(); var id = Guid.NewGuid();
        store.Rows.Add(new Company { CompanyId = id, VerifiedAt = DateTimeOffset.UtcNow });
        var detail = await Service(store).AdminGetAsync(id, default);
        Assert.Null(detail.RegistrationId); Assert.Empty(detail.Memberships);
    }
    [Fact]
    public async Task ListForwardsFiltersAndPreservesPaginationFromStore()
    {
        var store = new Store { Page = new([], 3, 10, 21) };
        var page = await Service(store).AdminListAsync(CompanyStatus.DEACTIVATED, "Acme", 3, 10, default);
        Assert.Same(store.Page, page);
        Assert.Equal((CompanyStatus.DEACTIVATED, "Acme", 3, 10), store.Request);
        Assert.Equal(1, store.Reads);
    }
    [Theory]
    [InlineData(0, 20, false)]
    [InlineData(1, 101, false)]
    [InlineData(1, 20, true)]
    public async Task InvalidListInputDoesNotReadStore(int page, int size, bool longSearch)
    {
        var store = new Store();
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service(store).AdminListAsync(null,
            longSearch ? new string('a', 256) : null, page, size, default));
        Assert.Equal(400, error.Status); Assert.Equal(0, store.Reads);
    }
    [Fact]
    public async Task PublicProfileKeepsMinimalIdentityWithoutContactOrLegalInformation()
    {
        var store = new Store(); var id = Guid.NewGuid();
        store.Rows.Add(new Company { CompanyId = id, Status = CompanyStatus.ACTIVE, DisplayName = "Public name",
            LegalName = "Private legal name", TaxId = "Private tax number", Email = "private@example.test", Phone = "0901234567", Address = "Private address" });
        var profile = await Service(store).PublicAsync(id, default);
        Assert.Equal("Public name", profile.Company.DisplayName);
        var json = System.Text.Json.JsonSerializer.Serialize(profile);
        foreach (var value in new[] { "Private legal name", "Private tax number", "private@example.test", "0901234567", "Private address" })
            Assert.DoesNotContain(value, json);
    }
    [Theory]
    [InlineData(CompanyStatus.PENDING_VERIFICATION)]
    [InlineData(CompanyStatus.SUSPENDED)]
    [InlineData(CompanyStatus.DEACTIVATED)]
    public async Task InactiveCompanyCannotExposePublicProfile(CompanyStatus status)
    {
        var store = new Store(); var id = Guid.NewGuid(); store.Rows.Add(new Company { CompanyId = id, Status = status });
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service(store).PublicAsync(id, default));
        Assert.Equal(404, error.Status);
    }
    private static CompanyProfileService Service(Store store) => new(store, new Actor(true), TimeProvider.System);
    private sealed class Actor(bool allowed) : IBusinessActor
    {
        public Guid AccountId => Guid.NewGuid();
        public Task SuperAdminAsync(CancellationToken ct) => allowed ? Task.CompletedTask : throw new BusinessException(403, "FORBIDDEN");
        public Task ApplicantAsync(CancellationToken ct) => throw new NotImplementedException();
        public Task OwnerAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task AssociationAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
    }
    private sealed class Store : ICompanyStore
    {
        public readonly List<object> Rows = [];
        public int Reads;
        public AdminCompanyPage Page = new([], 1, 20, 0);
        public (CompanyStatus? Status, string? Search, int Page, int Size)? Request;
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => throw new NotSupportedException();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read(Rows.OfType<T>().SingleOrDefault(p.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read<IReadOnlyList<T>>(Rows.OfType<T>().Where(p.Compile()).ToArray());
        public void Add<T>(T row) where T : class => throw new NotSupportedException();
        public void Remove<T>(T row) where T : class => throw new NotSupportedException();
        public void Touch(IVersionedEntity row) => throw new NotSupportedException();
        public Task SaveAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => throw new NotSupportedException();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenant, CancellationToken ct) => FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenant, ct);
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenant, Guid? company, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenant, Guid? company, MembershipInvitationStatus? status, int p, int s, DateTimeOffset n, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> p, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class => throw new NotImplementedException();
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid a, BusinessRegistrationStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct)
        { Request = (status, search, page, pageSize); return Read(Page); }
        private Task<T> Read<T>(T value) { Reads++; return Task.FromResult(value); }
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid t, ActiveStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid t, MembershipApplicationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
    }
}
