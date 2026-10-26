using System.Security.Cryptography;
using System.Text;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.InApp;

/// <summary>In-app topics a producer may raise. Each producer owns a fixed subset; text is rendered by the producer.</summary>
public static class InAppTopics
{
    public const string MembershipJoinDecision = "MEMBERSHIP_JOIN_DECISION";
    public const string MembershipActivated = "MEMBERSHIP_ACTIVATED";
    public const string MembershipRenewalDue = "MEMBERSHIP_RENEWAL_DUE";
    public const string MembershipExpired = "MEMBERSHIP_EXPIRED";
    public const string EventPublished = "EVENT_PUBLISHED";
    public const string MemberEngagementHighRisk = "MEMBER_ENGAGEMENT_HIGH_RISK";

    public static readonly IReadOnlyDictionary<string, (string Name, string Producer)> Catalog =
        new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            ["MEMBERSHIP_STATUS_CHANGED"] = ("Cập nhật tư cách hội viên", "company-membership-service"),
            [MembershipJoinDecision] = ("Kết quả yêu cầu gia nhập", "company-membership-service"),
            [MembershipActivated] = ("Hội viên được kích hoạt", "company-membership-service"),
            [MembershipRenewalDue] = ("Nhắc gia hạn gói hội viên", "company-membership-service"),
            [MembershipExpired] = ("Gói hội viên đã hết hạn", "company-membership-service"),
            // Platform-level (no tenant): the platform suspended or restored the company itself.
            ["COMPANY_STATUS_CHANGED"] = ("Trạng thái hoạt động của doanh nghiệp", "company-membership-service"),
            // Platform-level: a verification case of the company needs the owner or was decided.
            ["COMPANY_VERIFICATION_UPDATED"] = ("Xác minh hồ sơ doanh nghiệp", "company-membership-service"),
            [EventPublished] = ("Sự kiện mới của hiệp hội", "community-event-service"),
            ["VOTING_OPENED"] = ("Mời tham gia biểu quyết", "community-event-service"),
            ["VOTING_RESULTS_PUBLISHED"] = ("Đã công bố kết quả biểu quyết", "community-event-service"),
            ["EVENT_REGISTRATION_UPDATED"] = ("Đăng ký sự kiện đã được cập nhật", "community-event-service"),
            ["SURVEY_OPENED"] = ("Khảo sát mới của hiệp hội", "community-event-service"),
            ["ARTICLE_PUBLISHED"] = ("Tin tức mới của hiệp hội", "community-event-service"),
            [MemberEngagementHighRisk] = ("Hội viên có mức hoạt động thấp", "insights-audit-service"),
            ["PLATFORM_SUBSCRIPTION_RENEWAL_DUE"] = ("Nhắc gia hạn gói nền tảng", "platform-tenant-service"),
            ["TENANT_STATUS_CHANGED"] = ("Trạng thái hoạt động của hiệp hội", "platform-tenant-service"),
            ["SUPPORT_UPDATED"] = ("Yêu cầu hỗ trợ được cập nhật", "platform-tenant-service"),
            ["B2B_CONNECTION_UPDATED"] = ("Lời mời và kết nối doanh nghiệp", "b2b-networking-service"),
            ["B2B_MEETING_UPDATED"] = ("Cập nhật lịch hẹn giao thương", "b2b-networking-service"),
            ["B2B_MESSAGE"] = ("Tin nhắn giao thương mới", "b2b-networking-service"),
            ["B2B_INTRODUCTION"] = ("Lời giới thiệu doanh nghiệp", "b2b-networking-service"),
        };

    /// <summary>Stable topic row id derived from the code, so concurrent first use converges on one row.</summary>
    public static Guid TopicId(string code)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("bizconnect-in-app-topic:" + code));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50); hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash.AsSpan(0, 16));
    }
}

/// <summary>Producer request. EventId is the producer's idempotency key: a replay creates nothing new.</summary>
public sealed record InAppNotificationRequest(Guid EventId, string TopicCode, Guid? TenantId, string Title, string Body,
    string? ObjectType, Guid? ObjectId, IReadOnlyList<Guid> RecipientAccountIds);

public sealed record InAppNotificationResult(Guid NotificationId, bool Duplicate, int Recipients);

/// <summary>One recipient's view. NotificationId is the per-recipient row (what "mark read" targets).</summary>
public sealed record InAppNotificationView(Guid NotificationId, string TopicCode, Guid? TenantId, string Title, string Body,
    string? ObjectType, Guid? ObjectId, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

public sealed record InAppNotificationPage(IReadOnlyList<InAppNotificationView> Items, int Page, int PageSize, int Total, int UnreadCount);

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
}

/// <summary>Realtime fan-out after commit. Failures never undo the stored notification.</summary>
public interface IInAppNotificationPublisher
{
    Task PublishAsync(IReadOnlyList<CreatedInAppNotification> created, CancellationToken ct);
}

public sealed class InAppNotificationService(IInAppNotificationStore store, IInAppNotificationPublisher publisher, TimeProvider clock)
{
    public const int MaxRecipients = 1000;

    public async Task<InAppNotificationResult> CreateAsync(string producer, InAppNotificationRequest request, CancellationToken ct)
    {
        Validate(producer, request);
        var (result, created) = await store.CreateAsync(producer, request, clock.GetUtcNow(), ct);
        if (created.Count > 0)
        {
            try { await publisher.PublishAsync(created, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* Clients re-read the inbox on reconnect; delivery is durable in the database. */ }
        }
        return result;
    }

    public Task<InAppNotificationPage> ListAsync(Guid accountId, bool unreadOnly, int page, int pageSize, CancellationToken ct)
    {
        if (page is < 1 or > 10000 || pageSize is < 1 or > 100) throw new AdminFault(400, "INVALID_PAGINATION");
        return store.ListAsync(accountId, unreadOnly, page, pageSize, ct);
    }

    public async Task<InAppNotificationView> GetAsync(Guid accountId, Guid id, CancellationToken ct) =>
        await store.GetAsync(accountId, id, ct) ?? throw new AdminFault(404, "NOTIFICATION_NOT_FOUND");

    public Task<int> UnreadCountAsync(Guid accountId, CancellationToken ct) => store.UnreadCountAsync(accountId, ct);

    public async Task MarkReadAsync(Guid accountId, Guid notificationId, CancellationToken ct)
    {
        if (!await store.MarkReadAsync(accountId, notificationId, clock.GetUtcNow(), ct))
            throw new AdminFault(404, "NOTIFICATION_NOT_FOUND");
    }

    public Task<int> MarkAllReadAsync(Guid accountId, CancellationToken ct) => store.MarkAllReadAsync(accountId, clock.GetUtcNow(), ct);

    private static void Validate(string producer, InAppNotificationRequest request)
    {
        if (request.EventId == Guid.Empty || request.TenantId == Guid.Empty || request.ObjectId == Guid.Empty ||
            !InAppTopics.Catalog.TryGetValue(request.TopicCode ?? "", out var topic) || topic.Producer != producer ||
            !Text(request.Title, 300) || !Text(request.Body, 2000) ||
            request.ObjectType is not null && (!Text(request.ObjectType, 80) || !request.ObjectType.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_')) ||
            request.ObjectType is null != request.ObjectId is null ||
            request.RecipientAccountIds is null || request.RecipientAccountIds.Count is < 1 or > MaxRecipients ||
            request.RecipientAccountIds.Any(id => id == Guid.Empty) ||
            request.RecipientAccountIds.Distinct().Count() != request.RecipientAccountIds.Count)
            throw new AdminFault(400, "IN_APP_NOTIFICATION_INVALID");
    }

    private static bool Text(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max &&
        !value.Any(c => char.IsControl(c) && c is not '\n');
}
