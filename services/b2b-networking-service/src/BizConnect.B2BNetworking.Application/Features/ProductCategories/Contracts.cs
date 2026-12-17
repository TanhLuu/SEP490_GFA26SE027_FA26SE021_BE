using System.Text.Json.Serialization;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Application.Features.ProductCategories;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProductCategoryInput(string Code, string Name, Guid? ParentId = null, int? SortOrder = null,
    bool IsActive = true, long? ExpectedVersion = null);
public sealed record ProductCategoryItem(Guid ProductCategoryId, Guid? ParentId, string Code, string Name,
    int? SortOrder, bool IsActive, long Version, string? ParentName, bool ParentActive, bool IsAvailable)
{
    public static ProductCategoryItem From(ProductCategory x, bool hasActiveChildren) => new(x.ProductCategoryId, x.ParentId, x.Code, x.Name,
        x.SortOrder, x.IsActive, x.Version, x.Parent?.Name, x.Parent is null || x.Parent.IsActive,
        x.IsActive && (x.ParentId is null ? hasActiveChildren : x.Parent?.IsActive == true));
}
public sealed record ProductCategoryNode(Guid ProductCategoryId, string Code, string Name, int? SortOrder,
    IReadOnlyList<ProductCategoryNode> Children);
public sealed record ProductCategorySummary(Guid Id, string Code, string Name, string? ParentName);

public interface IProductCategoryStore
{
    Task<PagedResult<ProductCategoryItem>> ListAsync(string? search, bool? active, Guid? parentId, bool rootsOnly,
        int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<ProductCategory>> ActiveTreeAsync(CancellationToken ct);
    Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct);
    Task<ProductCategory?> FindAsync(Guid id, CancellationToken ct);
    Task<bool> HasChildrenAsync(Guid id, CancellationToken ct, bool activeOnly = false);
    Task<bool> IsUsedAsync(Guid id, CancellationToken ct);
    Task<bool> HasDuplicateAsync(ProductCategory item, CancellationToken ct);
    void Add(ProductCategory item);
    void Remove(ProductCategory item);
    Task SaveAsync(CancellationToken ct);
}
public static class ProductCategoryAccess
{
    public static void RequireAdmin(ICurrentActor actor)
    {
        if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (actor.Role != "SUPER_ADMIN" || actor.ScopeType != "PLATFORM") throw new RequestFailure(403, "PRODUCT_CATEGORY_ADMIN_REQUIRED");
    }
}
