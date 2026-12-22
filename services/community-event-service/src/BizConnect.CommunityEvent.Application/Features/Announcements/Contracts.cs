using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Announcements;
public interface IAnnouncementDeliveryStore
{
    /// <summary>The next step of an event's news: the publication or the opening of registration, or one batch of either.</summary>
    Task<T> WithEventAnnouncementAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct);
    /// <summary>Every publication message of the event, after waiting for one being sent right now; they stay locked until the step ends.</summary>
    Task<IReadOnlyList<OutboxMessage>> LockPublicationsAsync(Guid eventId, CancellationToken ct);
    Task<T> WithArticleAnnouncementAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct);
    Task<T> WithSurveyAnnouncementAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct);
    Task<T> WithLifecycleNoticeAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct);
    Task<T> WithFeeRequestAsync<T>(DateTimeOffset now, Guid? request, int maxAttempts, Func<OutboxMessage?, Task<T>> work, CancellationToken ct);
    Task<Event?> LockFeeEventAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<IReadOnlyList<PendingEventFee>> PendingFeesAsync(int batch, CancellationToken ct);
    /// <summary>Whether the event changed again, in the same way, after the change told by <paramref name="original"/>.</summary>
    Task<bool> NewerEventChangeAsync(Guid eventId, string kind, Guid original, DateTimeOffset changedAt, CancellationToken ct);
    /// <summary>Eligible memberships, page by page; <paramref name="pendingOnly"/> keeps those that have not voted.</summary>
    Task<Guid[]> VotingMembersAsync(Guid session, Guid? after, int take, CancellationToken ct, bool pendingOnly = false);
    /// <summary>The companies among <paramref name="companies"/> that have answered the survey.</summary>
    Task<Guid[]> SurveyRespondentsAsync(Guid survey, Guid[] companies, CancellationToken ct);
}

public sealed record PendingEventFee(Guid TenantId, Guid EventId, Guid RegistrationId, Guid AccountId, Guid CompanyId, Guid? BillingInvoiceId, DateTimeOffset RegisteredAt);
public interface IEventAnnouncementClient
{
    Task<IReadOnlyList<Guid>> MemberOwnersAsync(Guid tenant, CancellationToken ct);
    Task NotifyAsync(Guid eventId, EventAnnouncements.PublishedFact fact, string title, string body, Guid[] recipients, CancellationToken ct);
}

public interface IArticleAnnouncementClient
{
    /// <returns>Whether another page follows, and the cursor to read it with.</returns>
    Task<(bool HasMore, Guid? NextAfter)> DeliverPageAsync(Guid tenant, Guid articleId, string title, string body, Guid original, int page, Guid? after, CancellationToken ct);
}

public interface ISurveyAnnouncementClient
{
    Task NotifyAsync(Guid eventId, BizConnect.CommunityEvent.Domain.Surveys.Survey survey, Guid[] recipients, CancellationToken ct);
}

public interface ILifecycleNotificationClient
{
    Task NotifyAsync(Guid id, CommunityLifecycleNotice notice, Guid[] recipients, CancellationToken ct);
}

public sealed class AnnouncementDeliveryException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

public sealed class NotificationBrokerUnavailableException() : Exception("NOTIFICATION_BROKER_UNAVAILABLE");
public interface IAnnouncementObjectStore
{
    Task<Event?> EventAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<BizConnect.CommunityEvent.Domain.Content.Article?> ArticleAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<BizConnect.CommunityEvent.Domain.Surveys.Survey?> SurveyAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<BizConnect.CommunityEvent.Domain.Voting.VotingSession?> VotingAsync(Guid tenant, Guid id, CancellationToken ct);
}
