using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Queries.GetContentCategory;

public sealed record GetContentCategoryQuery(Guid TenantId, Guid Id) : IRequest<CategoryResponse>;

public sealed class GetContentCategoryQueryHandler(
    IContentRepository repository, ICommunityAccessAuthorizer access) : IRequestHandler<GetContentCategoryQuery, CategoryResponse>
{
    public async Task<CategoryResponse> Handle(GetContentCategoryQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_READ);
        return CategoryResponse.From(await repository.FindCategoryAsync(tenantId, id, ct) ?? throw new NotFoundException());
    }
}
