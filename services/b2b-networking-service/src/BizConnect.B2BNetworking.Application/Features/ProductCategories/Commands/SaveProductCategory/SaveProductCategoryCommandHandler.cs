using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using MediatR;
using BizConnect.B2BNetworking.Domain.Rules;

namespace BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.SaveProductCategory;
public sealed class SaveProductCategoryCommandHandler(IProductCategoryStore repository, ICurrentActor actor, IClock clock,
    IAdminActivityLog? activity = null)
    : IRequestHandler<SaveProductCategoryCommand, ProductCategoryItem>
{
    public async Task<ProductCategoryItem> Handle(SaveProductCategoryCommand r, CancellationToken ct)
    {
        ProductCategoryAccess.RequireAdmin(actor);
        if (r.Input.Code is null || r.Input.Name is null || r.Id == Guid.Empty ||
            r.Id.HasValue && r.Input.ExpectedVersion is null or < 0) throw new RequestFailure(400, "PRODUCT_CATEGORY_INVALID");
        var category = await BusinessNeedExecution.RunAsync(() => repository.TransactionAsync(async () =>
        {
            var input = r.Input;
            var item = r.Id is { } id
                ? await repository.FindAsync(id, ct) ?? throw new RequestFailure(404, "PRODUCT_CATEGORY_NOT_FOUND")
                : ProductCategoryRules.Create(input.Code, input.Name, input.ParentId, input.SortOrder, input.IsActive, clock.UtcNow);
            // Existing posts must keep referencing a leaf.
            if (r.Id.HasValue && item.ParentId is not null && input.ParentId is null && await repository.IsUsedAsync(item.ProductCategoryId, ct))
                throw new RequestFailure(409, "PRODUCT_CATEGORY_IN_USE");
            var preserveActive = r.Id.HasValue && item.IsActive && item.ParentId == input.ParentId;
            if (r.Id.HasValue)
                item.Update(input.Code, input.Name, input.ParentId, input.SortOrder, input.IsActive, input.ExpectedVersion!.Value, clock.UtcNow);
            item.Parent = item.ParentId is { } parentId ? await repository.FindAsync(parentId, ct) : null;
            ProductCategoryRules.ValidateParent(item, item.Parent, r.Id.HasValue && await repository.HasChildrenAsync(item.ProductCategoryId, ct));
            if (item.IsActive && !preserveActive && item.Parent is { IsActive: false })
                throw new RequestFailure(409, "PRODUCT_CATEGORY_INACTIVE");
            if (await repository.HasDuplicateAsync(item, ct)) throw new RequestFailure(409, "PRODUCT_CATEGORY_SAVE_CONFLICT");
            if (!r.Id.HasValue) repository.Add(item);
            await repository.SaveAsync(ct);
            var hasActiveChildren = item.ParentId is null && await repository.HasChildrenAsync(item.ProductCategoryId, ct, activeOnly: true);
            return ProductCategoryItem.From(item, hasActiveChildren);
        }, ct));
        if (activity is not null)
            await activity.RecordAsync(r.Id is null ? "ProductCategory_CREATED" : "ProductCategory_UPDATED", "ProductCategory", category.ProductCategoryId, null, ct);
        return category;
    }
}
