using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.DeleteProductCategory;
public sealed class DeleteProductCategoryCommandHandler(IProductCategoryStore repository, ICurrentActor actor, IAdminActivityLog? activity = null)
    : IRequestHandler<DeleteProductCategoryCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductCategoryCommand r, CancellationToken ct)
    {
        ProductCategoryAccess.RequireAdmin(actor);
        if (r.Id == Guid.Empty || r.ExpectedVersion is null or < 0) throw new RequestFailure(400, "PRODUCT_CATEGORY_INVALID");
        await repository.TransactionAsync(async () =>
        {
            var item = await repository.FindAsync(r.Id, ct) ?? throw new RequestFailure(404, "PRODUCT_CATEGORY_NOT_FOUND");
            if (item.Version != r.ExpectedVersion.Value) throw new RequestFailure(409, "PRODUCT_CATEGORY_VERSION_CONFLICT");
            if (await repository.HasChildrenAsync(r.Id, ct) || await repository.IsUsedAsync(r.Id, ct))
                throw new RequestFailure(409, "PRODUCT_CATEGORY_IN_USE");
            repository.Remove(item);
            await repository.SaveAsync(ct);
            return Unit.Value;
        }, ct);
        if (activity is not null) await activity.RecordAsync("ProductCategory_DELETED", "ProductCategory", r.Id, null, ct);
        return Unit.Value;
    }
}
