using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Commands.DeactivateContentCategory;

public sealed record DeactivateContentCategoryCommand(Guid TenantId, Guid Id) : IRequest<CategoryResponse>;

public sealed class DeactivateContentCategoryCommandHandler(
    IContentRepository repository, ICommunityUnitOfWork unitOfWork, ICommunityAccessAuthorizer access) : IRequestHandler<DeactivateContentCategoryCommand, CategoryResponse>
{
    public async Task<CategoryResponse> Handle(DeactivateContentCategoryCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var category = await repository.FindCategoryAsync(tenantId, id, ct) ?? throw new NotFoundException();
        category.Deactivate();
        await unitOfWork.SaveChangesAsync(ct);
        return CategoryResponse.From(category);
    }
}
