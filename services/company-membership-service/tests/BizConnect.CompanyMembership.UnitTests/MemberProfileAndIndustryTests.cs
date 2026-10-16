using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MemberProfileAndIndustryTests
{
    private readonly Store store = new();
    private readonly Actor actor = new();
    private IndustryCatalogService Catalog => new(store, actor, TimeProvider.System);

    [Theory]
    [InlineData("list")]
    [InlineData("get")]
    [InlineData("create")]
    [InlineData("update")]
    [InlineData("delete")]
    public async Task CatalogRejectsNonSaBeforeReadingOrWriting(string action)
    {
        actor.Sa = false;
        var error = await Assert.ThrowsAsync<BusinessException>(async () =>
        {
            if (action == "list") await Catalog.ListAsync(null, null, 1, 20, default);
            else if (action == "get") await Catalog.GetAsync(Guid.NewGuid(), default);
            else if (action == "delete") await Catalog.DeleteAsync(Guid.NewGuid(), default);
            else await Catalog.SaveAsync(action == "create" ? null : Guid.NewGuid(), Input(), default);
        });
        Assert.Equal(403, error.Status); Assert.Equal(0, store.Reads); Assert.Empty(store.Rows);
    }
    private static IndustryCatalogInput Input(string code = "TECH", string name = "Technology", ActiveStatus status = ActiveStatus.ACTIVE, Guid? parent = null) =>
        new() { Code = code, Name = name, Status = status, ParentIndustryId = parent };

    [Fact]
    public async Task CatalogNormalizesRejectsDuplicatesAndCanReactivate()
    {
        var item = await Catalog.SaveAsync(null, Input(" tech ", " Technology "), default);
        Assert.Equal("TECH", item.Code); Assert.Equal("Technology", item.Name);
        Assert.Equal("INDUSTRY_CODE_EXISTS", (await Assert.ThrowsAsync<BusinessException>(() => Catalog.SaveAsync(null, Input("tech"), default))).Code);
        await Catalog.SaveAsync(item.IndustryId, Input(status: ActiveStatus.INACTIVE), default);
        Assert.Empty((await Catalog.ListAsync(null, ActiveStatus.ACTIVE, 1, 20, default)).Items);
        await Catalog.SaveAsync(item.IndustryId, Input(), default);
        Assert.Single((await Catalog.ListAsync("tEcH", null, 1, 20, default)).Items);
        await Catalog.DeleteAsync(item.IndustryId, default); Assert.Empty(store.Rows);
    }
    [Fact]
    public async Task ReferencedIndustryIsRetainedAndEditsInvalidateCompanySnapshots()
    {
        var item = await Catalog.SaveAsync(null, Input(), default);
        var company = new Company { Address = "Registered address", Email = "private@example.test", CompanyId = Guid.NewGuid(), Version = 7 };
        store.Rows.Add(company); store.Rows.Add(new CompanyIndustry { CompanyId = company.CompanyId, IndustryId = item.IndustryId });
        Assert.Equal("INDUSTRY_IN_USE", (await Assert.ThrowsAsync<BusinessException>(() => Catalog.DeleteAsync(item.IndustryId, default))).Code);
        await Catalog.SaveAsync(item.IndustryId, Input(name: "Updated", status: ActiveStatus.INACTIVE), default);
        Assert.Equal(8, company.Version); Assert.NotEqual(default, company.UpdatedAt);
        Assert.Single(store.Rows.OfType<CompanyIndustry>());
    }
    [Fact]
    public async Task ParentCyclesMissingParentAndDeletionOfParentAreRejected()
    {
        var parent = await Catalog.SaveAsync(null, Input(), default);
        var child = await Catalog.SaveAsync(null, Input("CHILD", parent: parent.IndustryId), default);
        Assert.Equal("INDUSTRY_PARENT_CYCLE", (await Assert.ThrowsAsync<BusinessException>(() => Catalog.SaveAsync(parent.IndustryId, Input(parent: child.IndustryId), default))).Code);
        Assert.Equal("INDUSTRY_HAS_CHILDREN", (await Assert.ThrowsAsync<BusinessException>(() => Catalog.DeleteAsync(parent.IndustryId, default))).Code);
        Assert.Equal("INDUSTRY_NOT_FOUND", (await Assert.ThrowsAsync<BusinessException>(() => Catalog.SaveAsync(null, Input("NEW", parent: Guid.NewGuid()), default))).Code);
        await Catalog.SaveAsync(parent.IndustryId, Input(status: ActiveStatus.INACTIVE), default);
        Assert.Equal("INDUSTRY_PARENT_INACTIVE", (await Assert.ThrowsAsync<BusinessException>(() => Catalog.SaveAsync(null, Input("NEW", parent: parent.IndustryId), default))).Code);
    }
    [Fact]
    public async Task InactiveIndustryCannotBeNewlyAssignedButExistingLinkRemainsEditable()
    {
        var company = new Company { Address = "Registered address", Email = "private@example.test", CompanyId = Guid.NewGuid(), Status = CompanyStatus.ACTIVE };
        var industry = new Industry { IndustryId = Guid.NewGuid(), Status = ActiveStatus.INACTIVE };
        store.Rows.AddRange([company, industry]);
        var profiles = new CompanyProfileService(store, actor, TimeProvider.System);
        Assert.Equal("INDUSTRY_NOT_ACTIVE", (await Assert.ThrowsAsync<BusinessException>(() => profiles.IndustryAsync(company.CompanyId, industry.IndustryId, new VersionCommand { Version = 0 }, default))).Code);
        store.Rows.Add(new CompanyIndustry { CompanyId = company.CompanyId, IndustryId = industry.IndustryId });
        await profiles.IndustryAsync(company.CompanyId, industry.IndustryId, new VersionCommand { Version = 0 }, default);
        Assert.Equal(industry.IndustryId, Assert.Single(store.Rows.OfType<CompanyIndustry>()).IndustryId);
    }
    [Fact]
    public async Task SuspendedOwnerReadsTheProfileAndReasonButCannotChangeIt()
    {
        var company = new Company { CompanyId = Guid.NewGuid(), DisplayName = "Công ty", Status = CompanyStatus.SUSPENDED, StatusReason = "Hồ sơ sai sự thật" };
        store.Rows.Add(company);
        var profiles = new CompanyProfileService(store, actor, TimeProvider.System);
        Assert.Equal("Hồ sơ sai sự thật", (await profiles.GetAsync(company.CompanyId, default)).Company.StatusReason);
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Assert.ThrowsAsync<BusinessException>(() => profiles.UpdateAsync(company.CompanyId,
            new ProfileInput { DisplayName = "Tên mới", Version = 0 }, default))).Code);
        company.Status = CompanyStatus.DEACTIVATED;
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Assert.ThrowsAsync<BusinessException>(() => profiles.GetAsync(company.CompanyId, default))).Code);
    }
    [Theory]
    [InlineData(MembershipSourceType.APPLICATION)]
    [InlineData(MembershipSourceType.ADMIN_IMPORT)]
    public async Task MemberProfileUsesCompanyAndIamAndOnlyApprovedDocuments(MembershipSourceType source)
    {
        var member = new Membership { MembershipId = Guid.NewGuid(), TenantId = actor.Tenant, CompanyId = Guid.NewGuid(), SourceType = source };
        var company = new Company { Address = "Registered address", Email = "private@example.test", Phone = "0901234567", CompanyId = member.CompanyId, LegalName = "Legal", DisplayName = "Company", TaxId = "0123456789" };
        var registration = new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = company.CompanyId, Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = DateTimeOffset.UtcNow };
        var doc = new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = registration.RegistrationId, FileName = "legal.pdf", ContentType = "application/pdf" };
        store.Rows.AddRange([member, company, registration, doc,
            new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = company.CompanyId, Status = BusinessRegistrationStatus.REJECTED, ReviewedAt = DateTimeOffset.UtcNow.AddHours(1) }]);
        var owners = new Owners(company.CompanyId); var files = new Files();
        var service = new MemberProfileService(store, actor, owners, files);
        var result = await service.GetAsync(actor.Tenant, member.MembershipId, default);
        Assert.Equal(company.TaxId, result.Company.TaxId); Assert.Equal("Registered address", result.Company.Address);
        Assert.Equal("Owner", Assert.Single(result.Accounts).DisplayName); Assert.Equal("0901234567", result.Accounts[0].Phone);
        Assert.Equal(doc.DocumentId, Assert.Single(result.Registration!.Documents).DocumentId);
        await service.ViewDocumentAsync(actor.Tenant, member.MembershipId, doc.DocumentId, default);
        Assert.Equal(registration.RegistrationId, files.RegistrationId);
        Assert.Equal("DOCUMENT_NOT_FOUND", (await Assert.ThrowsAsync<BusinessException>(() => service.ViewDocumentAsync(actor.Tenant, member.MembershipId, Guid.NewGuid(), default))).Code);
        var foreignDocument = new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = Guid.NewGuid(), ContentType = "application/pdf" };
        store.Rows.Add(foreignDocument);
        Assert.Equal("DOCUMENT_NOT_FOUND", (await Assert.ThrowsAsync<BusinessException>(() => service.ViewDocumentAsync(actor.Tenant, member.MembershipId, foreignDocument.DocumentId, default))).Code);
        doc.ContentType = "text/html";
        Assert.Equal("DOCUMENT_PREVIEW_UNSUPPORTED", (await Assert.ThrowsAsync<BusinessException>(() => service.ViewDocumentAsync(actor.Tenant, member.MembershipId, doc.DocumentId, default))).Code);
        Assert.Equal("MEMBERSHIP_NOT_FOUND", (await Assert.ThrowsAsync<BusinessException>(() => service.GetAsync(actor.Tenant, Guid.NewGuid(), default))).Code);
    }
    [Fact]
    public async Task ForeignTenantCannotReadMemberProfileOrDocument()
    {
        var service = new MemberProfileService(store, actor, new Owners(Guid.NewGuid()), new Files());
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.GetAsync(Guid.NewGuid(), Guid.NewGuid(), default))).Status);
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.ViewDocumentAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), default))).Status);
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.PackageHistoryAsync(Guid.NewGuid(), Guid.NewGuid(), default))).Status);
        Assert.Equal(0, store.Reads);
    }
    [Fact]
    public async Task PackageHistoryUsesOnlyThisMembershipAndPurchasedVersionNames()
    {
        var member = new Membership { MembershipId = Guid.NewGuid(), TenantId = actor.Tenant };
        var offer = new MembershipPackageVersion { PackageVersionId = Guid.NewGuid(), Name = "Purchased name" };
        var invoice = Guid.NewGuid();
        store.Rows.AddRange([member, offer,
            new MembershipPackageSubscription { MembershipId = member.MembershipId, PackageVersionId = offer.PackageVersionId, BillingInvoiceId = invoice, Status = "PAID" },
            new MembershipPackageSubscription { MembershipId = Guid.NewGuid(), PackageVersionId = offer.PackageVersionId, Status = "PENDING" }]);
        var service = new MemberProfileService(store, actor, new Owners(Guid.NewGuid()), new Files());
        var term = Assert.Single(await service.PackageHistoryAsync(actor.Tenant, member.MembershipId, default));
        Assert.Equal("Purchased name", term.PackageName); Assert.Equal(invoice, term.BillingInvoiceId);
        Assert.Equal("PAID", term.Status);
    }
    private sealed class Actor : IBusinessActor
    {
        public bool Sa = true;
        public Guid Tenant { get; } = Guid.NewGuid();
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => Sa ? Task.CompletedTask : throw new BusinessException(403, "SUPER_ADMIN_REQUIRED");
        public Task OwnerAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task AssociationAsync(Guid tenant, CancellationToken ct) => tenant == Tenant ? Task.CompletedTask : throw new BusinessException(403, "ASSOCIATION_ADMIN_REQUIRED");
    }
    private sealed class Owners(Guid companyId) : ICompanyOwnerLookup
    {
        public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenantId, IReadOnlyList<Guid> ids, CancellationToken ct)
        { Assert.Equal(companyId, Assert.Single(ids)); return Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>([new(companyId, Guid.NewGuid(), "owner@example.test", "Owner", "0901234567")]); }
    }
    private sealed class Files : IDocumentStorage
    {
        public Guid RegistrationId;
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string name, CancellationToken ct)
        { Assert.Equal("registration", kind); RegistrationId = id; return Task.FromResult(new DocumentDownload("%PDF-1.7"u8.ToArray(), "application/pdf", name)); }
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream stream, string type, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Store : ICompanyStore
    {
        public readonly List<object> Rows = [];
        public int Reads;
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => action();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read(Rows.OfType<T>().SingleOrDefault(p.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read<IReadOnlyList<T>>(Rows.OfType<T>().Where(p.Compile()).ToArray());
        public void Add<T>(T row) where T : class => Rows.Add(row);
        public void Remove<T>(T row) where T : class => Rows.Remove(row);
        public void Touch(IVersionedEntity row) => row.Version++;
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenant, CancellationToken ct) => FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenant, ct);
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenant, Guid? company, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenant, Guid? company, MembershipInvitationStatus? status, int p, int s, DateTimeOffset n, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> p, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class
        { var items = Rows.OfType<T>().Where(p.Compile()).OrderBy(order.Compile()).ToArray(); return Read(new MembershipPage<T>(items.Skip((page - 1) * size).Take(size).ToArray(), page, size, items.Length)); }
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid a, BusinessRegistrationStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct)
        => throw new NotSupportedException();
        private Task<T> Read<T>(T value) { Reads++; return Task.FromResult(value); }
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid t, ActiveStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid t, MembershipApplicationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
    }
}
