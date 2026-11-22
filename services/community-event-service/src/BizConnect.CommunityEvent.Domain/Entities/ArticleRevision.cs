namespace BizConnect.CommunityEvent.Domain.Content;
public sealed class ArticleRevision
{
    public Guid RevisionId { get; set; }
    public Guid ArticleId { get; set; }
    public Guid EditedByAccountId { get; set; }
    public long Version { get; set; }
    public string Snapshot { get; set; } = "";
    public DateTimeOffset SavedAt { get; set; }
}
