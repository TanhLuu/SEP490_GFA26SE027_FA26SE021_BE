using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Commands.CreateArticle;

public sealed record CreateArticleCommand(Guid TenantId, ArticleWriteRequest Request) : IRequest<ArticleResponse>;

public sealed class CreateArticleCommandHandler(
    IContentRepository repository, ICommunityUnitOfWork unitOfWork, ICurrentActor actor,
    ICommunityAccessAuthorizer access, ContentPreparation preparation, TimeProvider clock) : IRequestHandler<CreateArticleCommand, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(CreateArticleCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var request = message.Request;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var article = Article.Create(tenantId, actor.AccountId!.Value, await preparation.CategoryForArticle(tenantId, request.CategoryId, ct),
            request.Title, request.Summary, request.Body, request.Visibility, request.Audiences ?? [], request.Media ?? [], clock.GetUtcNow());
        await preparation.VerifyAudiences(article, ct);
        repository.Add(article);
        await unitOfWork.SaveChangesAsync(ct);
        return ArticleResponse.From(article);
    }
}
