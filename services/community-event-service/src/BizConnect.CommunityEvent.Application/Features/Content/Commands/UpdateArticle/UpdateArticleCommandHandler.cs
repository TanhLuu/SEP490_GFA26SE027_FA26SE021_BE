using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.UpdateArticle;
public sealed class UpdateArticleCommandHandler(IContentStore repository, ICommunityUnitOfWork unitOfWork, ICommunityAccessAuthorizer access, TimeProvider clock, ICurrentActor actor, IArticleFileStore articleFiles, IArticleRevisionStore articlePort1) : IRequestHandler<UpdateArticleCommand, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(UpdateArticleCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var request = message.Request;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var article = await repository.FindArticleAsync(tenantId, id, ct) ?? throw new NotFoundException();
        ArticleRules.EnsureVersion(article, request.Version);
        if (article.Status is not (ArticleStatus.DRAFT or ArticleStatus.PUBLISHED))
            throw new ContentStateException();
        repository.ExpectVersion(article, request.Version);
        ArgumentNullException.ThrowIfNull(request.Content);
        var data = request.Content;
        await ValidateArticleFilesAsync(tenantId, actor.AccountId!.Value, data.Media ?? [], article.Media.Where(x => x.ObjectKey != null).Select(x => x.ObjectKey!).ToArray(), ct);
        articlePort1.AddRevision(ArticleRevisionRules.Capture(article, actor.AccountId!.Value, clock.GetUtcNow()));
        ArticleRules.Update(article, data.Title, data.Summary, data.Body, data.Visibility, data.Media ?? [], clock.GetUtcNow());
        ArticleRules.Presentation(article, data.BodyFormat, data.CoverObjectKey);
        await unitOfWork.SaveChangesAsync(ct);
        return ArticleResponse.From(article);
    }

    private async Task ValidateArticleFilesAsync(Guid tenant, Guid actor, IReadOnlyList<MediaMetadata> media, IReadOnlyList<string> existing, CancellationToken ct)
    {
        if (media.Any(x => x is null))
            throw new ArgumentException("Invalid media entry.");
        foreach (var item in media.Where(x => x.MediaType != ArticleMediaType.VIDEO_LINK))
        {
            if (existing.Contains(item.ObjectKey ?? ""))
                continue;
            if (!Guid.TryParseExact(item.ObjectKey, "D", out var id))
                throw new ArgumentException("Invalid uploaded file reference.");
            var file = await articleFiles.FindUploadAsync(tenant, id, actor, item.FileName, item.MediaType == ArticleMediaType.IMAGE, ct);
            if (file is null)
                throw new ArgumentException("Upload a file in this tenant before attaching it.");
            file.Retained = true;
        }
    }
}
