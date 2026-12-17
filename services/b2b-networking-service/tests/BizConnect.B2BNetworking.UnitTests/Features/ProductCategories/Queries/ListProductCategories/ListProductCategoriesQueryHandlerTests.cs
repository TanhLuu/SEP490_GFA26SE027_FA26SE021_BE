using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.ListProductCategories;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.ProductCategories.Queries.ListProductCategories;

public sealed class ListProductCategoriesQueryHandlerTests
{
    private readonly CategoryStore _store = new();
    private readonly TestActor _admin = TestActor.SuperAdmin();

    private sealed class CategoryStore : IProductCategoryStore
    {
        public List<ProductCategory> Items = [];
        public Task<IReadOnlyList<ProductCategory>> ActiveTreeAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ProductCategory>>(Items);
        public Task<PagedResult<ProductCategoryItem>> ListAsync(string? search, bool? active, Guid? parent, bool rootsOnly, int page, int size, CancellationToken ct)
        {
            var query = Items.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(x => x.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
            if (active.HasValue)
                query = query.Where(x => x.IsActive == active.Value);
            if (rootsOnly)
                query = query.Where(x => x.ParentId == null);
            else if (parent.HasValue)
                query = query.Where(x => x.ParentId == parent.Value);

            var list = query.Skip((page - 1) * size).Take(size)
                .Select(x => ProductCategoryItem.From(x, Items.Any(c => c.ParentId == x.ProductCategoryId && c.IsActive))).ToList();
            return Task.FromResult(new PagedResult<ProductCategoryItem>(list, page, size, query.Count()));
        }
        public Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<ProductCategory?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(x => x.ProductCategoryId == id));
        public Task<bool> HasChildrenAsync(Guid id, CancellationToken ct, bool activeOnly = false) => Task.FromResult(Items.Any(x => x.ParentId == id && (!activeOnly || x.IsActive)));
        public Task<bool> IsUsedAsync(Guid id, CancellationToken ct) => Task.FromResult(false);
        public Task<bool> HasDuplicateAsync(ProductCategory item, CancellationToken ct) => Task.FromResult(false);
        public void Add(ProductCategory item) => Items.Add(item);
        public void Remove(ProductCategory item) => Items.Remove(item);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public async Task ReturnsPagedCategoriesForAdmin()
    {
        var cat = ProductCategoryRules.Create("FOOD", "Food & Beverage", null, 1, true, TestData.T0);
        _store.Add(cat);

        var result = await new ListProductCategoriesQueryHandler(_store, _admin)
            .Handle(new ListProductCategoriesQuery(Page: 1, PageSize: 10), default);

        Assert.False(Assert.Single(result.Items).IsAvailable);
        Assert.Equal("FOOD", result.Items[0].Code);
        Assert.Equal("Food & Beverage", result.Items[0].Name);
        Assert.Equal(1, result.TotalCount);
    }

}
