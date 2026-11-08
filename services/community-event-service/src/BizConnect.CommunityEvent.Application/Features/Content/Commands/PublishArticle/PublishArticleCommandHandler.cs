using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.Content;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Integration;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
public sealed class PublishArticleCommandHandler(IContentStore repository, ICommunityUnitOfWork unitOfWork, IOutboxStore outbox, ICommunityAccessAuthorizer access, TimeProvider clock) : IRequestHandler<PublishArticleCommand, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(PublishArticleCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var version = message.Version;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        var article = await repository.FindArticleAsync(tenantId, id, ct) ?? throw new NotFoundException();
        ArticleRules.EnsureVersion(article, version);
        repository.ExpectVersion(article, version);
        var now = clock.GetUtcNow();
        ArticleRules.Publish(article, now);
        var eventId = Guid.NewGuid();
        var eventType = "CommunityArticlePublished";
        var payload = IntegrationPayload.Serialize(JsonSerializer.SerializeToElement(new { eventId, tenantId, articleId = article.ArticleId, notifyReaders = message.NotifyMembers, occurredAt = now, articleVersion = checked(article.Version + 1) }));
        outbox.Append(OutboxMessageRules.CreatePending(new MessageData(eventId, eventType, 1, payload, now, "Article", article.ArticleId)));
        // One shared EF SaveChanges transaction covers article, children and outbox.
        await unitOfWork.SaveChangesAsync(ct);
        return ArticleResponse.From(article);
    }
}
