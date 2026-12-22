using BizConnect.CommunityEvent.Domain.ValueObjects;
using System.Text.Json;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Rules;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal sealed class AnnouncementStore : IAnnouncementDeliveryStore, IAnnouncementObjectStore
{
    internal Survey SeedSurvey(SurveyStatus status = SurveyStatus.DRAFT, bool anonymous = false)
    {
        var survey = SurveyData.Survey(status, anonymous);
        Surveys.Add(survey);
        return survey;
    }

    internal Article SeedArticle(ArticleStatus status = ArticleStatus.DRAFT, ContentVisibility visibility = ContentVisibility.PUBLIC, IReadOnlyList<MediaMetadata>? media = null)
    {
        var article = TestData.Article(status, visibility, media);
        Articles.Add(article);
        return article;
    }

    public List<OutboxMessage> Messages { get; } = [];
    public EventStore Events { get; } = new();
    public List<Article> Articles { get; } = [];
    public List<Survey> Surveys { get; } = [];
    public List<VotingSession> Voting { get; } = [];
    public Guid[] Members { get; set; } = [TestData.Membership];
    public List<PendingEventFee> Fees { get; } = [];
    private Task<T> Work<T>(string kind, DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, int max = int.MaxValue, Guid? id = null)
        => work(Messages.FirstOrDefault(m => m.EventType == kind && (id is null || m.EventId == id) && (m.Status == OutboxStatus.PENDING || id is null && m.Status == OutboxStatus.FAILED && m.RetryCount < max && (m.NextAttemptAt ?? m.OccurredAt.AddSeconds(15 * (Math.Pow(2, m.RetryCount) - 1))) <= now)));
    public Task<T> WithEventAnnouncementAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => Work(EventAnnouncements.Published, now, work);
    public Task<IReadOnlyList<OutboxMessage>> LockPublicationsAsync(Guid eventId, CancellationToken ct) => Task.FromResult<IReadOnlyList<OutboxMessage>>(Messages.Where(m => m.EventType == EventAnnouncements.Published && m.AggregateId == eventId).ToArray());
    public Task<bool> NewerEventChangeAsync(Guid eventId, string kind, Guid original, DateTimeOffset changedAt, CancellationToken ct) => Task.FromResult(false);
    public Task<Event?> EventAsync(Guid tenant, Guid id, CancellationToken ct) => Events.FindAsync(tenant, id, ct);
    public Task<T> WithArticleAnnouncementAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => Work("CommunityArticlePublished", now, work);
    public Task<T> WithSurveyAnnouncementAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => Work("CommunitySurveyOpened", now, work);
    public Task<T> WithLifecycleNoticeAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => Work("CommunityLifecycleNotice", now, work);
    public Task<T> WithFeeRequestAsync<T>(DateTimeOffset now, Guid? request, int maxAttempts, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => Work("EventFeeInvoiceRequested", now, work, maxAttempts, request);
    public Task<Event?> LockFeeEventAsync(Guid tenant, Guid id, CancellationToken ct) => Events.FindAsync(tenant, id, ct);
    public Task<IReadOnlyList<PendingEventFee>> PendingFeesAsync(int batch, CancellationToken ct) => Task.FromResult<IReadOnlyList<PendingEventFee>>(Fees.Take(batch).ToArray());
    public Task<Guid[]> VotingMembersAsync(Guid session, Guid? after, int take, CancellationToken ct, bool pendingOnly = false) => Task.FromResult(Members.Order().Where(m => (after == null || m.CompareTo(after.Value) > 0) && (!pendingOnly || !Voted.Contains(m))).Take(take).ToArray());
    /// <summary>Memberships that have voted, and companies that have answered.</summary>
    public HashSet<Guid> Voted { get; } = [];
    public HashSet<Guid> Answered { get; } = [];
    public Task<Guid[]> SurveyRespondentsAsync(Guid survey, Guid[] companies, CancellationToken ct) => Task.FromResult(companies.Where(Answered.Contains).ToArray());
    public Task<Article?> ArticleAsync(Guid tenant, Guid id, CancellationToken ct) => Task.FromResult(Articles.SingleOrDefault(a => a.TenantId == tenant && a.ArticleId == id));
    public Task<Survey?> SurveyAsync(Guid tenant, Guid id, CancellationToken ct) => Task.FromResult(Surveys.SingleOrDefault(s => s.TenantId == tenant && s.SurveyId == id));
    public Task<VotingSession?> VotingAsync(Guid tenant, Guid id, CancellationToken ct) => Task.FromResult(Voting.SingleOrDefault(s => s.TenantId == tenant && s.VotingSessionId == id));
}
internal sealed class AnnouncementClient : IEventAnnouncementClient, IArticleAnnouncementClient, ISurveyAnnouncementClient, ILifecycleNotificationClient, IEventFeeOutcomeSender
{
    public Exception? Failure { get; set; }
    public bool MoreArticles { get; set; }
    public Guid[] Owners { get; set; } = [TestData.Account];
    public List<(Guid Id, Guid[] Recipients)> Notifications { get; } = [];
    public List<(Guid Tenant, Guid Article, Guid Original, int Page)> ArticlePages { get; } = [];
    public List<IRequest> Outcomes { get; } = [];
    public Task<IReadOnlyList<Guid>> MemberOwnersAsync(Guid tenant, CancellationToken ct) => Failure is null ? Task.FromResult<IReadOnlyList<Guid>>(Owners) : Task.FromException<IReadOnlyList<Guid>>(Failure);
    private Task Notify(Guid id, Guid[] recipients) { if (Failure is not null) return Task.FromException(Failure); Notifications.Add((id, recipients.ToArray())); return Task.CompletedTask; }
    public Task NotifyAsync(Guid eventId, EventAnnouncements.PublishedFact fact, string title, string body, Guid[] recipients, CancellationToken ct) => Notify(eventId, recipients);
    public List<(string Title, string Body)> ArticleTexts { get; } = [];
    public Guid? NextArticleAfter { get; set; }
    public List<Guid?> ArticleAfters { get; } = [];
    public Task<(bool HasMore, Guid? NextAfter)> DeliverPageAsync(Guid tenant, Guid articleId, string title, string body, Guid original, int page, Guid? after, CancellationToken ct) { if (Failure is not null) return Task.FromException<(bool, Guid?)>(Failure); ArticlePages.Add((tenant, articleId, original, page)); ArticleAfters.Add(after); ArticleTexts.Add((title, body)); return Task.FromResult((MoreArticles, MoreArticles ? NextArticleAfter : null)); }
    public Task NotifyAsync(Guid eventId, Survey survey, Guid[] recipients, CancellationToken ct) => Notify(eventId, recipients);
    public Task NotifyAsync(Guid id, CommunityLifecycleNotice notice, Guid[] recipients, CancellationToken ct) => Notify(id, recipients);
    public Task SendAsync(IRequest command, CancellationToken ct) { Outcomes.Add(command); return Failure is null ? Task.CompletedTask : Task.FromException(Failure); }
}
