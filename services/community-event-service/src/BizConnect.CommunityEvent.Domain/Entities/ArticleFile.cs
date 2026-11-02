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
