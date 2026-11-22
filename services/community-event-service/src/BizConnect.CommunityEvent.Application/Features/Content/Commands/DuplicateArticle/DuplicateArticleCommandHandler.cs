using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.DuplicateArticle;
/// <summary>
/// Copies title, summary, body, format, visibility, cover and attachments into a new draft written by the current
/// manager. Attachments share the source's retained files, so deleting either article keeps the other one's files.
/// </summary>
public sealed class DuplicateArticleCommandHandler(IContentStore repository, ICommunityUnitOfWork unitOfWork, ICurrentActor actor, ICommunityAccessAuthorizer access, TimeProvider clock) : IRequestHandler<DuplicateArticleCommand, ArticleResponse>
{
    public const string TitleSuffix = " (bản sao)";

    public async Task<ArticleResponse> Handle(DuplicateArticleCommand message, CancellationToken ct)
    {
        access.EnsureTenantPermission(message.TenantId, CommunityPermissions.CONTENT_MANAGE);
        var source = await repository.FindArticleAsync(message.TenantId, message.ArticleId, ct) ?? throw new NotFoundException();
        var media = source.Media.OrderBy(x => x.SortOrder)
            .Select(x => new MediaMetadata(x.MediaType, x.FileName, x.ObjectKey, x.ExternalUrl, x.SortOrder)).ToArray();
        var title = source.Title.Length + TitleSuffix.Length <= 300 ? source.Title + TitleSuffix : source.Title;
        var copy = ArticleRules.Create(message.TenantId, actor.AccountId!.Value, title, source.Summary, source.Body, source.Visibility, media, clock.GetUtcNow());
        ArticleRules.Presentation(copy, source.BodyFormat, source.CoverObjectKey);
        repository.Add(copy);
        await unitOfWork.SaveChangesAsync(ct);
        return ArticleResponse.From(copy);
    }
}
