using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using MediatR;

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
        var category = await BusinessNeedExecution.RunAsync(() => repository.SaveAsync(r.Id, r.Input, clock.UtcNow, ct));
        if (activity is not null)
            await activity.RecordAsync(r.Id is null ? "ProductCategory_CREATED" : "ProductCategory_UPDATED", "ProductCategory", category.ProductCategoryId, null, ct);
        return ProductCategoryItem.From(category);
    }
}
