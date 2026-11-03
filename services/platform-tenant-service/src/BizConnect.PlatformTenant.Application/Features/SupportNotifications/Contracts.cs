using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.SupportNotifications;

/// <summary>An outbox notice leased to this dispatcher; only the lease holder can complete it.</summary>
public sealed record ClaimedNotice(Guid EventId, Guid ClaimToken, string EventType, string Payload, int RetryCount);

/// <summary>The in-app notification handed to the Notification service.</summary>
public sealed record InAppNotice(Guid EventId, string TopicCode, Guid? TenantId, string Title, string Body, string ObjectType, Guid ObjectId,
    IReadOnlyList<Guid> RecipientAccountIds);

public interface ISupportNoticeOutbox
{
    /// <summary>Leases the next due notice of the given event types; null when none is due.</summary>
    Task<ClaimedNotice?> ClaimNextAsync(IReadOnlyList<string> eventTypes, DateTimeOffset now, TimeSpan lease, CancellationToken ct);

    /// <summary>Publishes the notice (no error) or schedules a retry; does nothing once the lease has expired.</summary>
    Task CompleteAsync(ClaimedNotice notice, string? error, DateTimeOffset now, CancellationToken ct);
}

public interface ISupportNoticeReader
{
    Task<TenantSubscription> SubscriptionAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct);
    Task<TenantSubscription[]> SubscriptionsAsync(Guid tenantId, CancellationToken ct);
    Task<bool> IsTenantActiveAsync(Guid tenantId, CancellationToken ct);
    Task<Tenant> TenantAsync(Guid tenantId, CancellationToken ct);
    /// <summary>Administrators assigned to an association that is still being set up.</summary>
    Task<Guid[]> AssignedAdministratorsAsync(Guid tenantId, CancellationToken ct);
    Task<SupportMessageKind> MessageKindAsync(Guid requestId, Guid messageId, CancellationToken ct);
}

/// <summary>Accounts IAM grants on one side (AA, SA, BUSINESS) of an association or company.</summary>
public interface ISupportNoticeRecipients
{
    Task<Guid[]> ForTenantAsync(Guid tenantId, string side, CancellationToken ct);
    Task<Guid[]> ForCompanyAsync(Guid companyId, string side, CancellationToken ct);
}

public interface IInAppNoticeSender
{
    /// <summary>False when no destination is configured (notices wait); throws when the configured destination is unsafe.</summary>
    bool IsConfigured();
    Task SendAsync(InAppNotice notice, CancellationToken ct);
}
