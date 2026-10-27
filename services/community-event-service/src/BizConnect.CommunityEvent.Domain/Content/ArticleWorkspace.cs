namespace BizConnect.CommunityEvent.Domain.Content;

public sealed class ArticleFile
{
    public Guid FileId { get; set; }
    public Guid TenantId { get; set; }
    public Guid UploadedByAccountId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string ChecksumSha256 { get; set; } = "";
    public int Size { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool Retained { get; set; }
}

public sealed class ArticleRevision
{
    public Guid RevisionId { get; set; }
    public Guid ArticleId { get; set; }
    public Guid EditedByAccountId { get; set; }
    public long Version { get; set; }
    public string Snapshot { get; set; } = "";
    public DateTimeOffset SavedAt { get; set; }
}

// One row per account/article. Refreshing a page does not increase the unique-reader count.
public sealed class ArticleRead
{
    public Guid ArticleId { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset FirstReadAt { get; set; }
    public DateTimeOffset LastReadAt { get; set; }
}
