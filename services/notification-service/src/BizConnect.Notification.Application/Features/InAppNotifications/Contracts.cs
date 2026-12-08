namespace BizConnect.Notification.Application.Features.InAppNotifications;

/// <summary>Producer request. EventId is the producer's idempotency key: a replay creates nothing new.</summary>
public sealed record InAppNotificationRequest(Guid EventId, string TopicCode, Guid? TenantId, string Title, string Body,
    string? ObjectType, Guid? ObjectId, IReadOnlyList<Guid> RecipientAccountIds);

public sealed record InAppNotificationResult(Guid NotificationId, bool Duplicate, int Recipients);

/// <summary>One recipient's view. NotificationId is the per-recipient row (what "mark read" targets).</summary>
public sealed record InAppNotificationView(Guid NotificationId, string TopicCode, Guid? TenantId, string Title, string Body,
    string? ObjectType, Guid? ObjectId, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

public sealed record InAppNotificationPage(IReadOnlyList<InAppNotificationView> Items, int Page, int PageSize, int Total, int UnreadCount)
{
    public DateTimeOffset AsOf { get; init; } = DateTimeOffset.UtcNow;
}

public sealed record CreatedInAppNotification(Guid AccountId, InAppNotificationView View);

public interface IInAppNotificationStore
{
    /// <summary>Creates the notification and recipients once per (producer, EventId); returns created rows (empty on replay).</summary>
    Task<(InAppNotificationResult Result, IReadOnlyList<CreatedInAppNotification> Created)> CreateAsync(
        string producer, InAppNotificationRequest request, DateTimeOffset now, CancellationToken ct);
    Task<InAppNotificationPage> ListAsync(Guid accountId, bool unreadOnly, int page, int pageSize, CancellationToken ct);
    Task<int> UnreadCountAsync(Guid accountId, CancellationToken ct);
    Task<InAppNotificationView?> GetAsync(Guid accountId, Guid id, CancellationToken ct);
    Task<bool> MarkReadAsync(Guid accountId, Guid notificationId, DateTimeOffset now, CancellationToken ct);
    Task<int> MarkAllReadAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
    Task<int> DeleteAllAsync(Guid accountId, DateTimeOffset before, CancellationToken ct);
}

/// <summary>Realtime fan-out after commit. Failures never undo the stored notification.</summary>
public interface IInAppNotificationPublisher
{
    Task PublishAsync(IReadOnlyList<CreatedInAppNotification> created, CancellationToken ct);
    Task InboxChangedAsync(Guid accountId, CancellationToken ct);
}
