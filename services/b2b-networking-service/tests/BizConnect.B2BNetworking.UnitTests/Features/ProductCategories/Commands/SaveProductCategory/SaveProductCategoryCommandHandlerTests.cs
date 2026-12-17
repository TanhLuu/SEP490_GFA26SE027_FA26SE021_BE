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

namespace BizConnect.B2BNetworking.UnitTests.Features.ProductCategories.Commands.SaveProductCategory;

public sealed class SaveProductCategoryCommandHandlerTests
{
    private readonly CategoryStore _store = new();
    private readonly TestActor _actor = TestActor.SuperAdmin();
    private Task<ProductCategoryItem> Save(Guid? id = null, ProductCategoryInput? input = null) =>
        new SaveProductCategoryCommandHandler(_store, _actor, new FixedClock()).Handle(new(id, input ?? new("FOOD", "Food", SortOrder: 0)), default);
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
    public async Task BusinessCannotManage() { _actor.Role = "BUSINESS_OWNER"; await Expect.Failure(() => Save(), "PRODUCT_CATEGORY_ADMIN_REQUIRED"); Assert.Equal(0, _store.Writes); }

    [Fact]
    public async Task CannotEnableChildUntilAdminReopensGroup()
    {
        var group = await Save(input: new("FOOD", "Food", SortOrder: 1, IsActive: false));
        var child = await Save(input: new("RICE", "Rice", group.ProductCategoryId, IsActive: false));
        var enable = new ProductCategoryInput("RICE", "Rice", group.ProductCategoryId, ExpectedVersion: child.Version);
        await Expect.Failure(() => Save(child.ProductCategoryId, enable), "PRODUCT_CATEGORY_INACTIVE");
    }

    [Fact]
    public async Task SuperAdminCreatesRootCategory()
    {
        var item = await Save();

        Assert.Equal(("FOOD", "Food", (Guid?)null), (item.Code, item.Name, item.ParentId));
        Assert.True(item.IsActive);
        Assert.False(item.IsAvailable);
        Assert.Single(_store.Items);
        Assert.Equal(1, _store.Writes);
    }
}
