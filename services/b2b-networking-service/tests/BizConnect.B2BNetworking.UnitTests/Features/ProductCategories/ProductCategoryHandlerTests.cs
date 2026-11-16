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
        new SaveProductCategoryCommandHandler(_store, _actor, new FixedClock()).Handle(new(id, input ?? new("FOOD", "Food", SortOrder: 0)), default);

    [Fact, UnitCase("FN-064-01", "UTCID04", "A", Pre = "Business owner", Input = "Save shared category", Return = "No store call", Exception = "RequestFailure 403 PRODUCT_CATEGORY_ADMIN_REQUIRED", Log = "None")]
    public async Task FN064_01_UTCID04_BusinessCannotManage() { _actor.Role = "BUSINESS_OWNER"; await Expect.Failure(() => Save(), "PRODUCT_CATEGORY_ADMIN_REQUIRED"); Assert.Equal(0, _store.Writes); }
    [Fact, UnitCase("FN-064-01", "UTCID05", "A", Pre = "Super Admin; leaf category used by a BUY/SELL post", Input = "Delete the category at its version",
        Return = "Category kept; nothing saved", Exception = "RequestFailure 409 PRODUCT_CATEGORY_IN_USE", Log = "None")]
    public async Task FN064_01_UTCID05_CategoryUsedByPostsIsNotDeleted()
    {
        var root = ProductCategoryRules.Create("FOOD", "Food", null, 1, true, TestData.T0);
        var leaf = ProductCategoryRules.Create("RICE", "Rice", root.ProductCategoryId, null, true, TestData.T0);
        _store.Items.AddRange([root, leaf]);
        _store.Used.Add(leaf.ProductCategoryId);

        await Expect.Failure(() => new DeleteProductCategoryCommandHandler(_store, _actor).Handle(new(leaf.ProductCategoryId, leaf.Version), default),
            "PRODUCT_CATEGORY_IN_USE");
        Assert.Contains(leaf, _store.Items);
        Assert.Equal(0, _store.Writes);
    }
    [Fact, UnitCase("FN-064-02", "UTCID01", "N", Pre = "Business owner; enabled/disabled groups and children", Input = "Read tree", Return = "Groups by display order/name/code, leaves by name/code; disabled branches hidden", Exception = "None", Log = "None")]
    public async Task FN064_02_UTCID01_TreeHidesDisabledBranches() {
        var root = ProductCategoryRules.Create("FOOD", "Food", null, 20, true, TestData.T0);
        var hidden = ProductCategoryRules.Create("HIDDEN", "Hidden", null, 10, false, TestData.T0);
        var first = ProductCategoryRules.Create("LOGISTICS", "Logistics", null, 1, true, TestData.T0);
        var tied = ProductCategoryRules.Create("TEXTILE", "Fabric", null, 20, true, TestData.T0);
        _store.Items.AddRange([root, hidden, tied, first,
            ProductCategoryRules.Create("RICE", "Rice", root.ProductCategoryId, null, true, TestData.T0),
            ProductCategoryRules.Create("COFFEE", "Coffee", root.ProductCategoryId, null, true, TestData.T0),
            ProductCategoryRules.Create("OFF", "Off", hidden.ProductCategoryId, null, true, TestData.T0),
            ProductCategoryRules.Create("INACTIVE", "Inactive", root.ProductCategoryId, null, false, TestData.T0)]);
        var tree = await new GetProductCategoryTreeQueryHandler(_store, TestActor.Owner(Guid.NewGuid())).Handle(new(), default);
        Assert.Equal(new[] { "LOGISTICS", "TEXTILE", "FOOD" }, tree.Select(x => x.Code));
        Assert.Equal(new[] { "COFFEE", "RICE" }, tree[2].Children.Select(x => x.Code));
        Assert.All(tree[2].Children, x => Assert.Null(x.SortOrder));
    }
    private sealed class CategoryStore : IProductCategoryStore
    {
        public int Writes; public string? Search; public bool? Active; public Guid? Parent; public int Page, Size;
        public List<ProductCategory> Items = [];
        public (Guid, long) Deleted;
        public Task<IReadOnlyList<ProductCategory>> ActiveTreeAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ProductCategory>>(Items);
        public Task<PagedResult<ProductCategory>> ListAsync(string? search, bool? active, Guid? parent, bool rootsOnly, int page, int size, CancellationToken ct) { (Search, Active, Parent, Page, Size) = (search, active, parent, page, size); return Task.FromResult(new PagedResult<ProductCategory>([], page, size, 0)); }
        public Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<ProductCategory?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(x => x.ProductCategoryId == id));
        public Task<bool> HasChildrenAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.Any(x => x.ParentId == id));
        public Task<bool> IsUsedAsync(Guid id, CancellationToken ct) => Task.FromResult(Used.Contains(id));
        public HashSet<Guid> Used = [];
        public Task<bool> HasDuplicateAsync(ProductCategory item, CancellationToken ct) => Task.FromResult(Items.Any(x => x.ProductCategoryId != item.ProductCategoryId &&
            (x.Code == item.Code || x.ParentId == item.ParentId && string.Equals(x.Name, item.Name, StringComparison.OrdinalIgnoreCase))));
        public void Add(ProductCategory item) => Items.Add(item);
        public void Remove(ProductCategory item) { Items.Remove(item); Deleted = (item.ProductCategoryId, item.Version); }
        public Task SaveAsync(CancellationToken ct) { Writes++; return Task.CompletedTask; }
    }
}
