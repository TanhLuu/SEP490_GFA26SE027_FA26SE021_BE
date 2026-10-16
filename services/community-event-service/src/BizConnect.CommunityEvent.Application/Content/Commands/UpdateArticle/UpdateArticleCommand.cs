using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Commands.UpdateArticle;

public sealed record UpdateArticleCommand(Guid TenantId, Guid Id, ArticleUpdateRequest Request) : IRequest<ArticleResponse>;

public sealed class UpdateArticleCommandHandler(
    IContentRepository repository, ICommunityUnitOfWork unitOfWork, ICommunityAccessAuthorizer access,
    ContentPreparation preparation, TimeProvider clock, ICurrentActor actor, IArticleWorkspaceStore workspace) : IRequestHandler<UpdateArticleCommand, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(UpdateArticleCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var request = message.Request;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var article = await repository.FindArticleAsync(tenantId, id, ct) ?? throw new NotFoundException();
        article.EnsureVersion(request.Version);
        if (article.Status is not ("DRAFT" or "PUBLISHED")) throw new ContentStateException();
        repository.ExpectVersion(article, request.Version);
        ArgumentNullException.ThrowIfNull(request.Content);
        var data = request.Content;
        await workspace.ValidateFilesAsync(tenantId,actor.AccountId!.Value,data.Media ?? [],article.Media.Where(x => x.ObjectKey != null).Select(x => x.ObjectKey!).ToArray(),ct);
        workspace.Capture(article,actor.AccountId!.Value,clock.GetUtcNow());
        article.Update(await preparation.CategoryForArticle(tenantId, data.CategoryId, ct), data.Title, data.Summary, data.Body,
            data.Visibility, data.Media ?? [], clock.GetUtcNow());
        article.Presentation(data.BodyFormat, data.CoverObjectKey);
        await unitOfWork.SaveChangesAsync(ct);
        return ArticleResponse.From(article);
    }
}
