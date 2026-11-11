using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.SaveProductCategory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.DeleteProductCategory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.ListProductCategories;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.GetProductCategoryTree;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.ProductCategories;

// FN-064-01 Manage product categories; FN-064-02 look up/select a category (proposed).
public sealed class ProductCategoryHandlerTests
{
    private readonly CategoryStore _store = new();
    private readonly TestActor _actor = TestActor.SuperAdmin();
    private Task<ProductCategoryItem> Save(Guid? id = null, ProductCategoryInput? input = null) =>
        new SaveProductCategoryCommandHandler(_store, _actor, new FixedClock()).Handle(new(id, input ?? new("FOOD", "Food")), default);

    [Fact, UnitCase("FN-064-01", "UTCID13", "N", Pre = "Super Admin", Input = "Save root", Return = "Store receives validated category and clock", Exception = "None", Log = "None")]
    public async Task FN064_01_UTCID13_SaSavesCategory() { var saved = await Save(); Assert.Equal("FOOD", saved.Code); Assert.Equal(1, _store.Writes); }
    [Fact, UnitCase("FN-064-01", "UTCID14", "A", Pre = "Business owner", Input = "Save shared category", Return = "No store call", Exception = "RequestFailure 403 PRODUCT_CATEGORY_ADMIN_REQUIRED", Log = "None")]
    public async Task FN064_01_UTCID14_BusinessCannotManage() { _actor.Role = "BUSINESS_OWNER"; await Expect.Failure(() => Save(), "PRODUCT_CATEGORY_ADMIN_REQUIRED"); Assert.Equal(0, _store.Writes); }
    [Fact, UnitCase("FN-064-01", "UTCID15", "A", Pre = "Anonymous caller", Input = "Save category", Return = "No store call", Exception = "RequestFailure 401 TRUSTED_ACTOR_REQUIRED", Log = "None")]
    public Task FN064_01_UTCID15_AnonymousCannotManage() { _actor.AccountId = null; return Expect.Failure(() => Save(), "TRUSTED_ACTOR_REQUIRED"); }
    [Fact, UnitCase("FN-064-01", "UTCID16", "A", Pre = "SA updates existing ID", Input = "Missing expectedVersion", Return = "No write", Exception = "RequestFailure 400 PRODUCT_CATEGORY_INVALID", Log = "None")]
    public Task FN064_01_UTCID16_UpdateRequiresVersion() => Expect.Failure(() => Save(Guid.NewGuid()), "PRODUCT_CATEGORY_INVALID");
    [Fact, UnitCase("FN-064-01", "UTCID17", "B", Pre = "SA; page size maximum 100", Input = "Page size 101", Return = "No read", Exception = "RequestFailure 400 INVALID_PAGINATION", Log = "None")]
    public Task FN064_01_UTCID17_PageSizeBounded() => Expect.Failure(() => new ListProductCategoriesQueryHandler(_store, _actor).Handle(new(PageSize: 101), default), "INVALID_PAGINATION");
    [Fact, UnitCase("FN-064-01", "UTCID18", "A", Pre = "SA deleting category", Input = "Missing expectedVersion", Return = "No deletion", Exception = "RequestFailure 400 PRODUCT_CATEGORY_INVALID", Log = "None")]
    public Task FN064_01_UTCID18_DeleteRequiresVersion() => Expect.Failure(() => new DeleteProductCategoryCommandHandler(_store, _actor).Handle(new(Guid.NewGuid(), null), default), "PRODUCT_CATEGORY_INVALID");
    [Fact, UnitCase("FN-064-01", "UTCID19", "N", Pre = "SA", Input = "List active leaves under one parent", Return = "All filter and pagination fields forwarded", Exception = "None", Log = "None")]
    public async Task FN064_01_UTCID19_ListForwardsFilters() {
        var parent = Guid.NewGuid(); await new ListProductCategoriesQueryHandler(_store, _actor).Handle(new("coffee", true, parent, Page: 2), default);
        Assert.Equal(("coffee", true, parent, 2, 20), (_store.Search, _store.Active, _store.Parent, _store.Page, _store.Size));
    }
    [Fact, UnitCase("FN-064-02", "UTCID05", "N", Pre = "Business owner; enabled/disabled groups and children", Input = "Read tree", Return = "Only active two-level tree in display order", Exception = "None", Log = "None")]
    public async Task FN064_02_UTCID05_TreeHidesDisabledBranches() {
        var root = ProductCategoryRules.Create("FOOD", "Food", null, 20, true, TestData.T0);
        var hidden = ProductCategoryRules.Create("HIDDEN", "Hidden", null, 10, false, TestData.T0);
        _store.Items.AddRange([root, hidden, ProductCategoryRules.Create("COFFEE", "Coffee", root.ProductCategoryId, 2, true, TestData.T0), ProductCategoryRules.Create("RICE", "Rice", root.ProductCategoryId, 1, true, TestData.T0), ProductCategoryRules.Create("OFF", "Off", hidden.ProductCategoryId, 0, true, TestData.T0)]);
        var tree = await new GetProductCategoryTreeQueryHandler(_store, TestActor.Owner(Guid.NewGuid())).Handle(new(), default);
        Assert.Equal("FOOD", Assert.Single(tree).Code); Assert.Equal(new[] { "RICE", "COFFEE" }, tree[0].Children.Select(x => x.Code));
    }
    [Fact, UnitCase("FN-064-02", "UTCID06", "A", Pre = "Anonymous", Input = "Read tree", Return = "No data", Exception = "RequestFailure 401 TRUSTED_ACTOR_REQUIRED", Log = "None")]
    public Task FN064_02_UTCID06_TreeRequiresLogin() { _actor.AccountId = null; return Expect.Failure(() => new GetProductCategoryTreeQueryHandler(_store, _actor).Handle(new(), default), "TRUSTED_ACTOR_REQUIRED"); }

    [Fact, UnitCase("FN-064-01", "UTCID20", "N", Pre = "SA deleting an unused category", Input = "Existing category ID, expectedVersion 3", Return = "Exactly one versioned deletion", Exception = "None", Log = "None")]
    public async Task FN064_01_UTCID20_DeleteForwardsVersion() {
        var id = Guid.NewGuid(); await new DeleteProductCategoryCommandHandler(_store, _actor).Handle(new(id, 3), default);
        Assert.Equal((id, 3L), _store.Deleted); Assert.Equal(1, _store.Writes);
    }
    [Fact, UnitCase("FN-064-01", "UTCID21", "A", Pre = "SUPER_ADMIN actor in tenant scope", Input = "Delete category", Return = "No deletion", Exception = "RequestFailure 403 PRODUCT_CATEGORY_ADMIN_REQUIRED", Log = "None")]
    public async Task FN064_01_UTCID21_DeleteRequiresPlatformScope() {
        _actor.ScopeType = "TENANT";
        await Expect.Failure(() => new DeleteProductCategoryCommandHandler(_store, _actor).Handle(new(Guid.NewGuid(), 0), default), "PRODUCT_CATEGORY_ADMIN_REQUIRED");
        Assert.Equal(0, _store.Writes);
    }

    private sealed class CategoryStore : IProductCategoryStore
    {
        public int Writes; public string? Search; public bool? Active; public Guid? Parent; public int Page, Size;
        public List<ProductCategory> Items = [];
        public (Guid, long) Deleted;
        public Task<IReadOnlyList<ProductCategory>> ActiveTreeAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ProductCategory>>(Items);
        public Task<PagedResult<ProductCategory>> ListAsync(string? search, bool? active, Guid? parent, bool rootsOnly, int page, int size, CancellationToken ct) { (Search, Active, Parent, Page, Size) = (search, active, parent, page, size); return Task.FromResult(new PagedResult<ProductCategory>([], page, size, 0)); }
        public Task<ProductCategory> SaveAsync(Guid? id, ProductCategoryInput input, DateTimeOffset now, CancellationToken ct) { Writes++; return Task.FromResult(ProductCategoryRules.Create(input.Code, input.Name, input.ParentId, input.SortOrder, input.IsActive, now)); }
        public Task DeleteAsync(Guid id, long version, CancellationToken ct) { Writes++; Deleted = (id, version); return Task.CompletedTask; }
    }
}
