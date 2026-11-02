using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Application.Features.Content;
public static class ArticleRevisionRules
{
    public static ArticleRevision Capture(Article article, Guid editor, DateTimeOffset now) => new()
    {
        RevisionId = Guid.NewGuid(),
        ArticleId = article.ArticleId,
        Version = article.Version,
        EditedByAccountId = editor,
        Snapshot = JsonSerializer.Serialize(ArticleResponse.From(article)),
        SavedAt = now
    };
}
