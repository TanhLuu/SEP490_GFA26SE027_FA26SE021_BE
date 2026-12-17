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

namespace BizConnect.B2BNetworking.UnitTests.Features.ProductCategories.Commands.DeleteProductCategory;

public sealed class DeleteProductCategoryCommandHandlerTests
{
    private readonly CategoryStore _store = new();
    private readonly TestActor _actor = TestActor.SuperAdmin();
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
    public async Task CategoryUsedByPostsIsNotDeleted()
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
}
