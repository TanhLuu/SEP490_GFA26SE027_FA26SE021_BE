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
    [Theory]
    [InlineData(CompanyStatus.ACTIVE)]
    [InlineData(CompanyStatus.SUSPENDED)]
    public async Task OwnerProfileLinksOnlyAnApprovedDossierOfThisCompanyAndApplicant(CompanyStatus status)
    {
        var store = new Store(); var id = Guid.NewGuid(); var applicant = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var approved = new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = id,
            ApplicantAccountId = applicant, Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = now.AddDays(-1) };
        store.Rows.AddRange([
            new Company { CompanyId = id, Status = status }, approved,
            new BusinessRegistration { CompanyId = id, ApplicantAccountId = applicant,
                Status = BusinessRegistrationStatus.UNDER_REVIEW, ReviewedAt = now },
            new BusinessRegistration { CompanyId = id, ApplicantAccountId = Guid.NewGuid(),
                Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = now },
            new BusinessRegistration { CompanyId = Guid.NewGuid(), ApplicantAccountId = applicant,
                Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = now }
        ]);
        var service = new CompanyProfileService(store, new Actor(false, applicant, true), TimeProvider.System);
        var profile = await service.GetAsync(id, default);
        Assert.Equal(approved.RegistrationId, profile.RegistrationId);
        Assert.Equal(id, profile.Company.CompanyId);
    }
    [Fact]
    public async Task OwnerWithoutAnAccessibleApprovedDossierStillReadsCompanyWithoutDossierReference()
    {
        var store = new Store(); var id = Guid.NewGuid();
        store.Rows.AddRange([
            new Company { CompanyId = id, Status = CompanyStatus.ACTIVE },
            new BusinessRegistration { CompanyId = id, ApplicantAccountId = Guid.NewGuid(), Status = BusinessRegistrationStatus.APPROVED }
        ]);
        var service = new CompanyProfileService(store, new Actor(false, Guid.NewGuid(), true), TimeProvider.System);
        Assert.Null((await service.GetAsync(id, default)).RegistrationId);
    }
    [Fact]
    public async Task OwnerDossierLookupRequiresOwnershipBeforeReadingAnyProfile()
    {
        var store = new Store();
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service(store).GetAsync(Guid.NewGuid(), default));
        Assert.Equal(403, error.Status); Assert.Equal(0, store.Reads);
    }
    public static IEnumerable<object[]> PublicCombinations => Enumerable.Range(0, 32).Select(value => new object[] { value });
    [Theory]
    [MemberData(nameof(PublicCombinations))]
    public async Task EveryFlagCombinationFiltersTheAnonymousProjection(int flags)
    {
        var store = new Store(); var id = Guid.NewGuid();
        store.Rows.Add(new Company { CompanyId = id, Status = CompanyStatus.ACTIVE, DisplayName = "Public name",
            Description = "Introduction", FoundedDate = new DateOnly(2010, 1, 1), Email = "company@example.test", Phone = "0901234567", Address = "Company address",
            PublicShowDescription = (flags & 1) != 0, PublicShowFoundedDate = (flags & 2) != 0, PublicShowEmail = (flags & 4) != 0,
            PublicShowPhone = (flags & 8) != 0, PublicShowAddress = (flags & 16) != 0 });
        var profile = await Service(store).PublicAsync(id, default);
        using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(profile));
        var company = json.RootElement.GetProperty("Company");
        foreach (var (field, bit) in new[] { ("Description", 1), ("FoundedDate", 2), ("Email", 4), ("Phone", 8), ("Address", 16) })
            Assert.Equal((flags & bit) != 0, company.TryGetProperty(field, out _));
        Assert.False(company.TryGetProperty("TaxId", out _));
    }
    [Fact]
    public async Task PublicProfileOmitsEveryDisabledFieldFromSerializedResponse()
    {
        var store = new Store(); var id = Guid.NewGuid();
        store.Rows.Add(new Company { CompanyId = id, Status = CompanyStatus.ACTIVE, DisplayName = "Public name",
            TaxId = "private-tax", LegalName = "private-legal", Description = "private-description",
            FoundedDate = new DateOnly(2010, 1, 1), Email = "private-email", Phone = "private-phone", Address = "private-address",
            PublicShowDescription = false, PublicShowFoundedDate = false });
        var json = System.Text.Json.JsonSerializer.Serialize(await Service(store).PublicAsync(id, default));
        Assert.Contains("Public name", json);
        foreach (var field in new[] { "FoundedDate", "Description", "Email", "Phone", "Address", "TaxId", "LegalName", "PublicShow" })
            Assert.DoesNotContain(field, json);
    }
    [Fact]
    public async Task OwnerConsentPublishesOnlySelectedCompanyContactFieldsAndCanBeWithdrawn()
    {
        var store = new Store(); var id = Guid.NewGuid();
        var company = new Company { CompanyId = id, Status = CompanyStatus.ACTIVE, Version = 7,
            DisplayName = "Public name", Description = "Introduction", FoundedDate = new DateOnly(2010, 1, 1),
            Email = "company@example.test", Phone = "0901234567", Address = "Company address" };
        store.Rows.Add(company);
        var service = new CompanyProfileService(store, new Actor(false, owner: true), TimeProvider.System);
        await service.UpdatePublicSettingsAsync(id, new() { Version = 7, ShowDescription = true, ShowFoundedDate = false,
            ShowEmail = true, ShowPhone = false, ShowAddress = true }, default);
        var profile = await service.PublicAsync(id, default);
        Assert.Equal(company.Email, profile.Company.Email); Assert.Equal(company.Address, profile.Company.Address);
        Assert.Null(profile.Company.Phone); Assert.Null(profile.Company.FoundedDate);
        Assert.Equal(1, store.Writes);
        var recorded = Assert.Single(store.Added.OfType<CompanyProfileChange>());
        Assert.Equal(("PUBLIC_SETTINGS", "DESCRIPTION,EMAIL,ADDRESS"), (recorded.Field, recorded.NewValue));
        await service.UpdatePublicSettingsAsync(id, new() { Version = company.Version, ShowDescription = false, ShowFoundedDate = false,
            ShowEmail = false, ShowPhone = false, ShowAddress = false }, default);
        profile = await service.PublicAsync(id, default);
        Assert.Null(profile.Company.Email); Assert.Null(profile.Company.Address); Assert.Null(profile.Company.Description);
    }
    [Theory]
    [InlineData("description")]
    [InlineData("foundedDate")]
    [InlineData("email")]
    [InlineData("phone")]
    [InlineData("address")]
    public async Task CannotPublishMissingDataAndDoesNotWrite(string field)
    {
        var store = new Store(); var id = Guid.NewGuid();
        store.Rows.Add(new Company { CompanyId = id, Status = CompanyStatus.ACTIVE });
        var service = new CompanyProfileService(store, new Actor(false, owner: true), TimeProvider.System);
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.UpdatePublicSettingsAsync(id,
            new() { Version = 0, ShowDescription = field == "description", ShowFoundedDate = field == "foundedDate",
                ShowEmail = field == "email", ShowPhone = field == "phone", ShowAddress = field == "address" }, default));
        Assert.Equal("PUBLIC_PROFILE_FIELD_EMPTY", error.Code); Assert.Equal(0, store.Writes);
    }
    [Fact]
    public async Task PublishingSettingsRequiresAllFlagsAndCurrentVersion()
    {
        var store = new Store(); var id = Guid.NewGuid(); store.Rows.Add(new Company { CompanyId = id, Status = CompanyStatus.ACTIVE, Version = 3 });
        var service = new CompanyProfileService(store, new Actor(false, owner: true), TimeProvider.System);
        Assert.Equal("PUBLIC_PROFILE_SETTINGS_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() => service.UpdatePublicSettingsAsync(id,
            new() { Version = 3 }, default))).Code);
        Assert.Equal("CONCURRENCY_CONFLICT", (await Assert.ThrowsAsync<BusinessException>(() => service.UpdatePublicSettingsAsync(id,
            new() { Version = 2, ShowDescription = false, ShowFoundedDate = false, ShowEmail = false, ShowPhone = false, ShowAddress = false }, default))).Code);
        Assert.Equal(0, store.Writes);
    }
    [Fact]
    public async Task PublishingSettingsRequiresOwnerAuthorityBeforeReadingAndCannotWriteSuspendedCompany()
    {
        var store = new Store(); var id = Guid.NewGuid(); store.Rows.Add(new Company { CompanyId = id, Status = CompanyStatus.SUSPENDED });
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => Service(store).UpdatePublicSettingsAsync(id, new() { Version = 0 }, default))).Status);
        Assert.Equal(0, store.Reads);
        var service = new CompanyProfileService(store, new Actor(false, owner: true), TimeProvider.System);
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Assert.ThrowsAsync<BusinessException>(() => service.UpdatePublicSettingsAsync(id, new() { Version = 0 }, default))).Code);
        Assert.Equal(0, store.Writes);
    }
    [Fact]
    public async Task PublicRepresentativeRequiresConsentAndReadsFreshIamNameOnly()
    {
        var store = new Store(); var id = Guid.NewGuid(); var company = new Company { CompanyId = id, Status = CompanyStatus.ACTIVE, VerifiedAt = DateTimeOffset.UtcNow };
        store.Rows.Add(company); var names = new Names();
        var service = new CompanyProfileService(store, new Actor(true), TimeProvider.System, names);
        var profile = await service.PublicAsync(id, default);
        Assert.Null(profile.Company.RepresentativeName); Assert.True(profile.Company.Verified); Assert.Equal(0, names.Reads);
        company.PublicShowRepresentative = true;
        Assert.Equal("Current name", (await service.PublicAsync(id, default)).Company.RepresentativeName);
        names.Name = "New current name";
        Assert.Equal("New current name", (await service.PublicAsync(id, default)).Company.RepresentativeName);
        names.Unavailable = true;
        Assert.Null((await service.PublicAsync(id, default)).Company.RepresentativeName);
    }
    private sealed class Names : ICompanyRepresentativeLookup
    {
        public string Name = "Current name"; public bool Unavailable; public int Reads;
        public Task<string?> NameAsync(Guid companyId, CancellationToken ct)
        { Reads++; return Unavailable ? throw new BusinessException(503, "IAM_OWNER_LOOKUP_UNAVAILABLE") : Task.FromResult<string?>(Name); }
    }
    private static CompanyProfileService Service(Store store) => new(store, new Actor(true), TimeProvider.System);
    private sealed class Actor(bool allowed, Guid? accountId = null, bool owner = false) : IBusinessActor
    {
        public Guid AccountId { get; } = accountId ?? Guid.NewGuid();
        public Task SuperAdminAsync(CancellationToken ct) => allowed ? Task.CompletedTask : throw new BusinessException(403, "FORBIDDEN");
        public Task ApplicantAsync(CancellationToken ct) => throw new NotImplementedException();
        public Task OwnerAsync(Guid id, CancellationToken ct) => owner ? Task.CompletedTask : throw new BusinessException(403, "COMPANY_OWNER_REQUIRED");
        public Task AssociationAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
    }
    private sealed class Store : ICompanyStore
    {
        public readonly List<object> Rows = [];
        public int Reads;
        public int Writes;
        public AdminCompanyPage Page = new([], 1, 20, 0);
        public (CompanyStatus? Status, string? Search, int Page, int Size)? Request;
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => throw new NotSupportedException();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read(Rows.OfType<T>().SingleOrDefault(p.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read<IReadOnlyList<T>>(Rows.OfType<T>().Where(p.Compile()).ToArray());
        public List<object> Added { get; } = [];
        public void Add<T>(T row) where T : class => Added.Add(row);
        public void Remove<T>(T row) where T : class => throw new NotSupportedException();
        public void Touch(IVersionedEntity row) { row.Version++; }
        public Task SaveAsync(CancellationToken ct) { Writes++; return Task.CompletedTask; }
        public Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => action();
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
