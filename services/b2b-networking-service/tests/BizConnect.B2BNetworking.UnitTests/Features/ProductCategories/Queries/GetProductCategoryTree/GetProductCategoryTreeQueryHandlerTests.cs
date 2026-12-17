using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.DeleteProductCategory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.SaveProductCategory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.GetProductCategoryTree;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.ListProductCategories;
using BizConnect.B2BNetworking.Application.Features.ProductCategories;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.ProductCategories.Queries.GetProductCategoryTree;

public sealed class GetProductCategoryTreeQueryHandlerTests
{
    private readonly CategoryStore _store = new();
    private sealed class CategoryStore : IProductCategoryStore
    {
        public int Writes; public string? Search; public bool? Active; public Guid? Parent; public int Page, Size;
        public List<ProductCategory> Items = [];
        public (Guid, long) Deleted;
        public Task<IReadOnlyList<ProductCategory>> ActiveTreeAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ProductCategory>>(Items);
        public Task<PagedResult<ProductCategoryItem>> ListAsync(string? search, bool? active, Guid? parent, bool rootsOnly, int page, int size, CancellationToken ct) { (Search, Active, Parent, Page, Size) = (search, active, parent, page, size); return Task.FromResult(new PagedResult<ProductCategoryItem>([], page, size, 0)); }
        public Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<ProductCategory?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(x => x.ProductCategoryId == id));
        public Task<bool> HasChildrenAsync(Guid id, CancellationToken ct, bool activeOnly = false) => Task.FromResult(Items.Any(x => x.ParentId == id && (!activeOnly || x.IsActive)));
        public Task<bool> IsUsedAsync(Guid id, CancellationToken ct) => Task.FromResult(Used.Contains(id));
        public HashSet<Guid> Used = [];
        public Task<bool> HasDuplicateAsync(ProductCategory item, CancellationToken ct) => Task.FromResult(Items.Any(x => x.ProductCategoryId != item.ProductCategoryId &&
            (x.Code == item.Code || x.ParentId == item.ParentId && string.Equals(x.Name, item.Name, StringComparison.OrdinalIgnoreCase))));
        public void Add(ProductCategory item) => Items.Add(item);
        public void Remove(ProductCategory item) { Items.Remove(item); Deleted = (item.ProductCategoryId, item.Version); }
        public Task SaveAsync(CancellationToken ct) { Writes++; return Task.CompletedTask; }
    }

    [Fact]
    public async Task TreeHidesDisabledBranches() {
        var root = ProductCategoryRules.Create("FOOD", "Food", null, 20, true, TestData.T0);
        var hidden = ProductCategoryRules.Create("HIDDEN", "Hidden", null, 10, false, TestData.T0);
        var first = ProductCategoryRules.Create("LOGISTICS", "Logistics", null, 1, true, TestData.T0);
        var tied = ProductCategoryRules.Create("TEXTILE", "Fabric", null, 20, true, TestData.T0);
        _store.Items.AddRange([root, hidden, tied, first,
            ProductCategoryRules.Create("FREIGHT", "Freight", first.ProductCategoryId, null, true, TestData.T0),
            ProductCategoryRules.Create("RICE", "Rice", root.ProductCategoryId, null, true, TestData.T0),
            ProductCategoryRules.Create("COFFEE", "Coffee", root.ProductCategoryId, null, true, TestData.T0),
            ProductCategoryRules.Create("OFF", "Off", hidden.ProductCategoryId, null, true, TestData.T0),
            ProductCategoryRules.Create("INACTIVE", "Inactive", root.ProductCategoryId, null, false, TestData.T0)]);
        var tree = await new GetProductCategoryTreeQueryHandler(_store, TestActor.Owner(Guid.NewGuid())).Handle(new(), default);
        Assert.Equal(new[] { "LOGISTICS", "FOOD" }, tree.Select(x => x.Code));
        Assert.Equal(new[] { "COFFEE", "RICE" }, tree[1].Children.Select(x => x.Code));
        Assert.All(tree[1].Children, x => Assert.Null(x.SortOrder));
    }
}
