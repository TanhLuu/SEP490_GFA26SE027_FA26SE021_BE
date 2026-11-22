using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Content;
public sealed class ArticleMedia
{
    public Guid ArticleMediaId { get; set; }
    public Guid ArticleId { get; set; }
    public ArticleMediaType MediaType { get; set; }
    public string? FileName { get; set; }
    public string? ObjectKey { get; set; }
    public string? ExternalUrl { get; set; }
    public int SortOrder { get; set; }
}
