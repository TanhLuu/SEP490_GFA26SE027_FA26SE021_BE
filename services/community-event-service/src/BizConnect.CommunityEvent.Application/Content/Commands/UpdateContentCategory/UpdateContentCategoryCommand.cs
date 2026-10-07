using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Commands.UpdateContentCategory;

public sealed record UpdateContentCategoryCommand(Guid TenantId, Guid Id, CategoryWriteRequest Request) : IRequest<CategoryResponse>;

public sealed class UpdateContentCategoryCommandHandler(
    IContentRepository repository, ICommunityUnitOfWork unitOfWork, ICommunityAccessAuthorizer access) : IRequestHandler<UpdateContentCategoryCommand, CategoryResponse>
{
    public async Task<CategoryResponse> Handle(UpdateContentCategoryCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var request = message.Request;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var category = await repository.FindCategoryAsync(tenantId, id, ct) ?? throw new NotFoundException();
        category.Update(request.Name, request.Description);
        if (await repository.CategoryNameExistsAsync(tenantId, category.Name, id, ct)) throw new ConflictException();
        await unitOfWork.SaveChangesAsync(ct);
        return CategoryResponse.From(category);
    }
}
