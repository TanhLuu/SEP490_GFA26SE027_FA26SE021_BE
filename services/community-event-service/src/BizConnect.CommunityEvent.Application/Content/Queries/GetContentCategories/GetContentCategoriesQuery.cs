using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Queries.GetContentCategories;

public sealed record GetContentCategoriesQuery(Guid TenantId, PageRequest Page) : IRequest<PageResult<CategoryResponse>>;

public sealed class GetContentCategoriesQueryHandler(
    IContentRepository repository, ICommunityAccessAuthorizer access) : IRequestHandler<GetContentCategoriesQuery, PageResult<CategoryResponse>>
{
    public Task<PageResult<CategoryResponse>> Handle(GetContentCategoriesQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var page = message.Page;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_READ);
        return repository.CategoriesAsync(tenantId, page, ct);
    }
}
