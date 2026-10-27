using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Catalog;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class CompanyCatalogTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 22, 0, 0, 0, TimeSpan.Zero);
    private sealed record Actor(Guid? AccountId, Guid? CompanyId, string? Role = "BUSINESS_OWNER", string? ScopeType = "COMPANY") : ICurrentActor
    {
        public Guid? TenantId => null;
        public IReadOnlySet<string> Permissions => new HashSet<string>();
    }
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => Now; }

    [Fact]
    public void Catalog_normalizes_content_checks_money_and_preserves_owner_when_hidden()
    {
        var company = Guid.NewGuid();
        var item = CompanyCatalogItem.Create(company, "PRODUCT", "  Túi giấy  ", null, null, null, Now);
        Assert.Equal("Túi giấy", item.Name);
        Assert.Equal(CatalogItemStatus.ACTIVE, item.Status);
        item.Update("SERVICE", "In túi", "Theo mẫu", 12000m, null, "HIDDEN", 1, Now.AddMinutes(1));
        Assert.Equal(company, item.CompanyId);
        Assert.Equal(2, item.Version);
        Assert.True(Assert.Throws<BusinessNeedRuleViolation>(() => item.Update("SERVICE", "Tên khác", null, null, null, "ACTIVE", 1, Now)).Conflict);
        foreach (var price in new[] { -1m, 1.123m, 10000000000000000m })
            Assert.Throws<BusinessNeedRuleViolation>(() => CompanyCatalogItem.Create(company, "PRODUCT", "Tên", null, price, null, Now));
        Assert.Throws<BusinessNeedRuleViolation>(() => CompanyCatalogItem.Create(company, "BUY", "Tên", null, null, null, Now));
        Assert.Throws<BusinessNeedRuleViolation>(() => CompanyCatalogItem.Create(company, "PRODUCT", " \n ", null, null, null, Now));
    }

    [Fact]
    public async Task Ownership_cannot_be_overridden_and_stale_updates_do_not_save()
    {
        var company = Guid.NewGuid(); var store = new CatalogStore();
        var mutations = new CatalogMutations(new Actor(Guid.NewGuid(), company), store, new Companies(), new Clock());
        var details = new CatalogDetails("SERVICE", "Dịch vụ in");
        Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => mutations.CreateAsync(new(Guid.NewGuid(), details), default))).Status);
        Assert.Equal(0, store.Saves);
        var created = await mutations.CreateAsync(new(company, details), default);
        await mutations.UpdateAsync(new(company, created.CatalogItemId, details, "HIDDEN", 1), default);
        Assert.Equal(2, store.Saves);
        var conflict = await Assert.ThrowsAsync<RequestFailure>(() => mutations.UpdateAsync(new(company, created.CatalogItemId, details, "ACTIVE", 1), default));
        Assert.Equal("CATALOG_VERSION_CONFLICT", conflict.Code);
        Assert.Equal(2, store.Saves);
        var another = new CatalogMutations(new Actor(Guid.NewGuid(), Guid.NewGuid()), store, new Companies(), new Clock());
        Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => another.UpdateAsync(new(company, created.CatalogItemId, details, "ACTIVE", 2), default))).Status);
    }

    [Fact]
    public async Task Association_discovery_requires_both_memberships_and_never_requests_hidden_items()
    {
        var company = Guid.NewGuid(); var target = Guid.NewGuid(); var tenant = Guid.NewGuid();
        var directory = new Directory(tenant, target); var store = new CatalogStore();
        var handler = new GetAssociationCatalogHandler(new Actor(Guid.NewGuid(), company), store, directory, new Authority());
        await handler.Handle(new(tenant, target), default);
        Assert.False(store.IncludeHidden);
        Assert.Equal(target, store.ListedCompany);
        Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => handler.Handle(new(Guid.NewGuid(), target), default))).Status);
        Assert.Equal(404, (await Assert.ThrowsAsync<RequestFailure>(() => handler.Handle(new(tenant, Guid.NewGuid()), default))).Status);
    }

    private sealed class CatalogStore : ICompanyCatalogStore
    {
        private readonly List<CompanyCatalogItem> items = [];
        public int Saves;
        public bool IncludeHidden;
        public Guid ListedCompany;
        public void Add(CompanyCatalogItem item) => items.Add(item);
        public Task SaveAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
        public Task ValidateUnitAsync(Guid? unitId, Guid? previousUnitId, CancellationToken ct) => Task.CompletedTask;
        public Task<CompanyCatalogItem?> FindAsync(Guid companyId, Guid itemId, CancellationToken ct) => Task.FromResult(items.SingleOrDefault(x => x.CompanyId == companyId && x.CatalogItemId == itemId));
        public Task<PagedResult<CatalogItemView>> ListAsync(Guid companyId, bool includeHidden, Pagination page, CancellationToken ct)
        { IncludeHidden = includeHidden; ListedCompany = companyId; return Task.FromResult(new PagedResult<CatalogItemView>([], page.Page, page.PageSize, 0)); }
    }
    private sealed class Directory(Guid tenant, Guid target) : ICompanyDirectoryRepository
    {
        public Task<bool> HasEligibleMembershipAsync(Guid tenantId, Guid companyId, CancellationToken ct) => Task.FromResult(tenantId == tenant);
        public Task<CompanyView?> GetAsync(Guid companyId, DirectoryAccess access, CancellationToken ct) => Task.FromResult<CompanyView?>(companyId == target ? new(companyId, "Demo", null, null, []) : null);
        public Task<PagedResult<CompanyView>> SearchAsync(SearchCompaniesQuery query, DirectoryAccess access, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Authority : ICompanyAuthority
    {
        public Task<bool> RefreshAsync(Guid company, CancellationToken ct) => Task.FromResult(true);
        public Task RefreshDirectoryAsync(CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Companies : IBusinessNeedRepository
    {
        public Task<bool> IsCompanyActiveAsync(Guid companyId, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> AreScopesEligibleAsync(Guid companyId, IReadOnlyCollection<Guid> tenantIds, CancellationToken ct) => throw new NotSupportedException();
        public Task<BusinessNeed?> GetForMutationAsync(Guid companyId, Guid needId, CancellationToken ct) => throw new NotSupportedException();
        public void Add(BusinessNeed need) => throw new NotSupportedException();
        public Task<PagedResult<BusinessNeedView>> GetMineAsync(GetMyBusinessNeedsQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<BusinessNeedView?> GetOwnedAsync(Guid companyId, Guid needId, CancellationToken ct) => throw new NotSupportedException();
        public Task<PagedResult<BusinessNeedView>> SearchAsync(SearchBusinessNeedsQuery query, Guid callerCompanyId, CancellationToken ct) => throw new NotSupportedException();
        public Task<BusinessNeedView?> GetDiscoverableAsync(Guid tenantId, Guid needId, Guid callerCompanyId, CancellationToken ct) => throw new NotSupportedException();
    }
}
