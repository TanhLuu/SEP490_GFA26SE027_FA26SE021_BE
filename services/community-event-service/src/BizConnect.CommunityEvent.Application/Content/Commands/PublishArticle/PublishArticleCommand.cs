using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Integration;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Commands.PublishArticle;

public sealed record PublishArticleCommand(Guid TenantId, Guid Id, long Version) : IRequest<ArticleResponse>;

public sealed class PublishArticleCommandHandler(
    IContentRepository repository, ICommunityUnitOfWork unitOfWork, IOutboxRepository outbox,
    ICommunityAccessAuthorizer access, ContentPreparation preparation, TimeProvider clock) : IRequestHandler<PublishArticleCommand, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(PublishArticleCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var version = message.Version;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var article = await repository.FindArticleAsync(tenantId, id, ct) ?? throw new NotFoundException();
        article.EnsureVersion(version);
        repository.ExpectVersion(article, version);
        var now = clock.GetUtcNow();
        // Check lifecycle before calling upstream, so repeated/stale requests always conflict.
        article.Publish(now);
        await preparation.VerifyAudiences(article, ct);
        var eventId = Guid.NewGuid();
        var eventType = "CommunityArticlePublished";
        var payload = IntegrationPayload.Serialize(JsonSerializer.SerializeToElement(new
        {
            eventId,
            tenantId,
            articleId = article.ArticleId,
            occurredAt = now,
            articleVersion = checked(article.Version + 1)
        }));
        outbox.Append(OutboxMessage.CreatePending(new MessageData(eventId, eventType, 1, payload, now, "Article", article.ArticleId)));
        // One shared EF SaveChanges transaction covers article, children and outbox.
        await unitOfWork.SaveChangesAsync(ct);
        return ArticleResponse.From(article);
    }
}
