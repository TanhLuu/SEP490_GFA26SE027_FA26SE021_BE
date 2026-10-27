using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Catalog;

public sealed record CatalogItemView(Guid CatalogItemId, Guid CompanyId, string Kind, string Name,
    string? Description, decimal? Price, Guid? UnitId, string? UnitName, string Status,
    long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    public static CatalogItemView From(CompanyCatalogItem item) => new(item.CatalogItemId, item.CompanyId,
        item.Kind.ToString(), item.Name, item.Description, item.Price, item.UnitId, item.Unit?.Name, item.Status.ToString(),
        item.Version, item.CreatedAt, item.UpdatedAt);
}
public sealed record CatalogDetails(string Kind, string Name, string? Description = null, decimal? Price = null, Guid? UnitId = null);
public sealed record CreateCatalogItemCommand(Guid CompanyId, CatalogDetails Details) : IRequest<CatalogItemView>;
public sealed record UpdateCatalogItemCommand(Guid CompanyId, Guid CatalogItemId, CatalogDetails Details,
    string Status, long ExpectedVersion) : IRequest<CatalogItemView>;
public sealed record GetMyCatalogQuery(Guid CompanyId, int Page = 1, int PageSize = 20) : IRequest<PagedResult<CatalogItemView>>;
public sealed record GetAssociationCatalogQuery(Guid TenantId, Guid TargetCompanyId, int Page = 1, int PageSize = 20)
    : IRequest<PagedResult<CatalogItemView>>;

public interface ICompanyCatalogStore
{
    Task<PagedResult<CatalogItemView>> ListAsync(Guid companyId, bool includeHidden, Pagination page, CancellationToken ct);
    Task<CompanyCatalogItem?> FindAsync(Guid companyId, Guid itemId, CancellationToken ct);
    Task ValidateUnitAsync(Guid? unitId, Guid? previousUnitId, CancellationToken ct);
    void Add(CompanyCatalogItem item);
    Task SaveAsync(CancellationToken ct);
}

public sealed class CatalogMutations(ICurrentActor actor, ICompanyCatalogStore store,
    IBusinessNeedRepository companies, IClock clock)
{
    public Task<CatalogItemView> CreateAsync(CreateCatalogItemCommand request, CancellationToken ct) =>
        BusinessNeedExecution.RunAsync(async () =>
        {
            BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
            await BusinessNeedAuthorization.RequireActiveCompanyAsync(companies, request.CompanyId, ct);
            var d = request.Details;
            var item = CompanyCatalogItem.Create(request.CompanyId, d.Kind, d.Name, d.Description, d.Price, d.UnitId, clock.UtcNow);
            await store.ValidateUnitAsync(item.UnitId, null, ct);
            store.Add(item);
            await store.SaveAsync(ct);
            return CatalogItemView.From(item);
        });

    public Task<CatalogItemView> UpdateAsync(UpdateCatalogItemCommand request, CancellationToken ct) =>
        BusinessNeedExecution.RunAsync(async () =>
        {
            BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
            await BusinessNeedAuthorization.RequireActiveCompanyAsync(companies, request.CompanyId, ct);
            var item = await store.FindAsync(request.CompanyId, request.CatalogItemId, ct)
                ?? throw new RequestFailure(404, "CATALOG_ITEM_NOT_FOUND");
            var d = request.Details;
            await store.ValidateUnitAsync(d.UnitId, item.UnitId, ct);
            item.Update(d.Kind, d.Name, d.Description, d.Price, d.UnitId, request.Status, request.ExpectedVersion, clock.UtcNow);
            await store.SaveAsync(ct);
            return CatalogItemView.From(item);
        });
}
public sealed class CreateCatalogItemHandler(CatalogMutations mutations) : IRequestHandler<CreateCatalogItemCommand, CatalogItemView>
{
    public Task<CatalogItemView> Handle(CreateCatalogItemCommand request, CancellationToken ct) => mutations.CreateAsync(request, ct);
}
public sealed class UpdateCatalogItemHandler(CatalogMutations mutations) : IRequestHandler<UpdateCatalogItemCommand, CatalogItemView>
{
    public Task<CatalogItemView> Handle(UpdateCatalogItemCommand request, CancellationToken ct) => mutations.UpdateAsync(request, ct);
}
public sealed class GetMyCatalogHandler(ICurrentActor actor, ICompanyCatalogStore store)
    : IRequestHandler<GetMyCatalogQuery, PagedResult<CatalogItemView>>
{
    public Task<PagedResult<CatalogItemView>> Handle(GetMyCatalogQuery request, CancellationToken ct)
    {
        BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
        var page = new Pagination(request.Page, request.PageSize); _ = page.Offset;
        return store.ListAsync(request.CompanyId, true, page, ct);
    }
}
public sealed class GetAssociationCatalogHandler(ICurrentActor actor, ICompanyCatalogStore store,
    ICompanyDirectoryRepository directory, ICompanyAuthority authority)
    : IRequestHandler<GetAssociationCatalogQuery, PagedResult<CatalogItemView>>
{
    public async Task<PagedResult<CatalogItemView>> Handle(GetAssociationCatalogQuery request, CancellationToken ct)
    {
        var page = new Pagination(request.Page, request.PageSize); _ = page.Offset;
        var access = await new DirectoryAuthorization(actor, directory).AuthorizeAsync(request.TenantId, ct);
        if (!await authority.RefreshAsync(request.TargetCompanyId, ct) ||
            await directory.GetAsync(request.TargetCompanyId, access, ct) is null)
            throw new RequestFailure(404, "COMPANY_NOT_FOUND");
        return await store.ListAsync(request.TargetCompanyId, false, page, ct);
    }
}
