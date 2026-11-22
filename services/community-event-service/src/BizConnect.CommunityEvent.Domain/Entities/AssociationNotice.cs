using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Content;
// A short message the association must be sure its members receive (unlike a news article, which is read at will).
public sealed class AssociationNotice
{
    public Guid NoticeId { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = null!;
    public string Body { get; set; } = null!;
    public NoticePriority Priority { get; set; }
    public NoticeAudienceType AudienceType { get; set; }
    public List<Guid> PackageIds { get; set; } = [];
    public int? ExpiringWithinDays { get; set; }
    public NoticeStatus Status { get; set; } = NoticeStatus.SENDING;
    public int RecipientCount { get; set; }
    public int ReminderCount { get; set; }
    public DateTimeOffset? LastRemindedAt { get; set; }
    public Guid CreatedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public long Version { get; set; }
}
