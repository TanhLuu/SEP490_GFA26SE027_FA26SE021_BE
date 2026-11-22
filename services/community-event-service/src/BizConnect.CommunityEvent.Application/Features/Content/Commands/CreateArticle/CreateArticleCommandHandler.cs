using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.CreateArticle;
public sealed class CreateArticleCommandHandler(IContentStore repository, ICommunityUnitOfWork unitOfWork, ICurrentActor actor, ICommunityAccessAuthorizer access, TimeProvider clock, IArticleFileStore articleFiles) : IRequestHandler<CreateArticleCommand, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(CreateArticleCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var request = message.Request;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var article = ArticleRules.Create(tenantId, actor.AccountId!.Value, request.Title, request.Summary, request.Body, request.Visibility, request.Media ?? [], clock.GetUtcNow());
        ArticleRules.Presentation(article, request.BodyFormat, request.CoverObjectKey);
        await ValidateArticleFilesAsync(tenantId, actor.AccountId!.Value, request.Media ?? [], [], ct);
        repository.Add(article);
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
