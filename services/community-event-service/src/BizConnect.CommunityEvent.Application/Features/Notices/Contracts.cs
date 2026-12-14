using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.Features.Notices;

public sealed record NoticeWriteRequest(string Title, string Body,
    [property: System.Text.Json.Serialization.JsonRequired] NoticePriority Priority,
    [property: System.Text.Json.Serialization.JsonRequired] NoticeAudienceType AudienceType,
    IReadOnlyList<Guid>? PackageIds = null, int? ExpiringWithinDays = null);
public sealed record NoticeReminderRequest(long Version);

/// <param name="ReadCount">Recipients who opened the notice; with <paramref name="RecipientCount"/> it gives the read rate.</param>
/// <param name="ReminderBlockedBy">Why "remind unread" is unavailable now (NOTICE_REMINDER_LIMIT, …), or null when allowed.</param>
public sealed record NoticeView(Guid NoticeId, Guid TenantId, string Title, string Body, NoticePriority Priority,
    NoticeAudienceType AudienceType, IReadOnlyList<Guid> PackageIds, int? ExpiringWithinDays, NoticeStatus Status,
    int RecipientCount, int ReadCount, int ReminderCount, DateTimeOffset? LastRemindedAt, string? ReminderBlockedBy,
    DateTimeOffset CreatedAt, DateTimeOffset? SentAt, long Version);

public sealed record NoticeRecipientView(Guid CompanyId, string? CompanyName, Guid AccountId, DateTimeOffset DeliveredAt, DateTimeOffset? ReadAt);
public sealed record MemberNoticeView(Guid NoticeId, Guid TenantId, string Title, string Body, NoticePriority Priority,
    DateTimeOffset DeliveredAt, DateTimeOffset? ReadAt);

/// <summary>A member company and the owner account that receives its notices.</summary>
public sealed record NoticeOwner(Guid CompanyId, Guid AccountId);
/// <param name="NextAfter">Cursor for the next page (the last company of this one).</param>
public sealed record NoticeAudiencePage(IReadOnlyList<NoticeOwner> Owners, bool HasMore, Guid? NextAfter = null);

/// <summary>Association notices and their statistics (administration side).</summary>
public interface INoticeStore
{
    void Add(AssociationNotice notice);
    void ExpectVersion(AssociationNotice notice, long version);
    Task<AssociationNotice?> FindAsync(Guid tenant, Guid notice, CancellationToken ct);
    Task<PageResult<AssociationNotice>> ListAsync(Guid tenant, PageRequest page, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, int>> ReadCountsAsync(Guid tenant, IReadOnlyCollection<Guid> notices, CancellationToken ct);
}

/// <summary>Frozen recipient lists: delivery, read state and the member's own notices.</summary>
public interface INoticeRecipientStore
{
    /// <summary>Adds the owners not yet recorded for the notice and returns them (a retried page adds nobody twice).</summary>
    Task<IReadOnlyList<NoticeOwner>> AddNewAsync(AssociationNotice notice, IReadOnlyList<NoticeOwner> owners, DateTimeOffset now, CancellationToken ct);
    Task<int> UnreadCountAsync(Guid tenant, Guid notice, CancellationToken ct);
    /// <summary>Unread recipient accounts after <paramref name="after"/>, ordered by account id (keyset paging for reminders).</summary>
    Task<IReadOnlyList<Guid>> UnreadAccountsAsync(Guid tenant, Guid notice, Guid? after, int take, CancellationToken ct);
    Task<PageResult<NoticeRecipient>> RecipientsAsync(Guid tenant, Guid notice, bool unreadOnly, PageRequest page, CancellationToken ct);
    Task<NoticeRecipient?> FindAsync(Guid tenant, Guid notice, Guid account, CancellationToken ct);
    Task<PageResult<MemberNoticeView>> MemberNoticesAsync(Guid tenant, Guid account, PageRequest page, CancellationToken ct);
    Task<MemberNoticeView?> MemberNoticeAsync(Guid tenant, Guid account, Guid notice, CancellationToken ct);
}

/// <summary>Member owner accounts of the association matching a notice audience, 100 companies per page.</summary>
public interface INoticeAudienceDirectory
{
    Task<NoticeAudiencePage> PageAsync(AssociationNotice notice, int page, Guid? after, CancellationToken ct);
}

/// <summary>In-app (and the push it raises) for a batch of recipients; the batch id makes retries idempotent.</summary>
public interface INoticeDeliveryClient
{
    Task NotifyAsync(Guid tenant, Guid notice, Guid batch, string title, string body, IReadOnlyList<Guid> accounts, CancellationToken ct);
}

/// <summary>Claims one pending notice delivery or reminder outbox message inside a transaction.</summary>
public interface INoticeDeliveryStore
{
    Task<T> WithNoticeDeliveryAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct);
}

public static class NoticeMessages
{
    public const string Sent = "CommunityNoticeSent";
    public const string Reminder = "CommunityNoticeReminder";
    public const int ReminderBatch = 500;

    /// <summary>Notification text: the title itself, marked when important or a reminder, with the start of the body.</summary>
    public static (string Title, string Body) Text(AssociationNotice notice, bool reminder)
    {
        var prefix = reminder ? "Nhắc lại: " : notice.Priority == NoticePriority.IMPORTANT ? "Thông báo quan trọng: " : "Thông báo hiệp hội: ";
        var body = notice.Body.Length <= 200 ? notice.Body : notice.Body[..197] + "...";
        return (prefix + notice.Title, body);
    }

    public static NoticeView View(AssociationNotice notice, int readCount, int unread, DateTimeOffset now) => new(notice.NoticeId,
        notice.TenantId, notice.Title, notice.Body, notice.Priority, notice.AudienceType, notice.PackageIds, notice.ExpiringWithinDays,
        notice.Status, notice.RecipientCount, readCount, notice.ReminderCount, notice.LastRemindedAt,
        Domain.Rules.AssociationNoticeRules.ReminderBlock(notice, unread, now), notice.CreatedAt, notice.SentAt, notice.Version);
}
