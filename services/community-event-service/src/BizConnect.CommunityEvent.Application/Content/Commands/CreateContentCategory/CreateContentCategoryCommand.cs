using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Commands.CreateContentCategory;

public sealed record CreateContentCategoryCommand(Guid TenantId, CategoryWriteRequest Request) : IRequest<CategoryResponse>;

public sealed class CreateContentCategoryCommandHandler(
    IContentRepository repository, ICommunityUnitOfWork unitOfWork, ICommunityAccessAuthorizer access,
    TimeProvider clock) : IRequestHandler<CreateContentCategoryCommand, CategoryResponse>
{
    public async Task<CategoryResponse> Handle(CreateContentCategoryCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var request = message.Request;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var category = ContentCategory.Create(tenantId, request.Name, request.Description, clock.GetUtcNow());
        if (await repository.CategoryNameExistsAsync(tenantId, category.Name, null, ct)) throw new ConflictException();
        repository.Add(category);
        await unitOfWork.SaveChangesAsync(ct);
        return CategoryResponse.From(category);
    }
}
