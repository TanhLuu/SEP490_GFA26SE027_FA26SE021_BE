namespace BizConnect.CommunityEvent.Domain.Content;
// One row per notice and member owner account, frozen when the notice is sent; ReadAt is the first time it was opened.
public sealed class NoticeRecipient
{
    public Guid NoticeId { get; set; }
    public Guid TenantId { get; set; }
    public Guid AccountId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTimeOffset DeliveredAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
