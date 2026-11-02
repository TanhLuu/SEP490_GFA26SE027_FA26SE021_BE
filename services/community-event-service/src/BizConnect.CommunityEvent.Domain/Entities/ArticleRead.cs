namespace BizConnect.CommunityEvent.Domain.Content;
// One row per account/article. Refreshing a page does not increase the unique-reader count.
public sealed class ArticleRead
{
    public Guid ArticleId { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset FirstReadAt { get; set; }
    public DateTimeOffset LastReadAt { get; set; }
}
