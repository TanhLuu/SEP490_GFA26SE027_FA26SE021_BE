using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Commands.CreateArticle;

public sealed record CreateArticleCommand(Guid TenantId, ArticleWriteRequest Request) : IRequest<ArticleResponse>;

public sealed class CreateArticleCommandHandler(
    IContentRepository repository, ICommunityUnitOfWork unitOfWork, ICurrentActor actor,
    ICommunityAccessAuthorizer access, ContentPreparation preparation, TimeProvider clock, IArticleWorkspaceStore workspace) : IRequestHandler<CreateArticleCommand, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(CreateArticleCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var request = message.Request;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var article = Article.Create(tenantId, actor.AccountId!.Value, await preparation.CategoryForArticle(tenantId, request.CategoryId, ct),
            request.Title, request.Summary, request.Body, request.Visibility, request.Media ?? [], clock.GetUtcNow());
        article.Presentation(request.BodyFormat, request.CoverObjectKey);
        await workspace.ValidateFilesAsync(tenantId,actor.AccountId!.Value,request.Media ?? [],[],ct);
        repository.Add(article);
        await unitOfWork.SaveChangesAsync(ct);
        return ArticleResponse.From(article);
    }
}
