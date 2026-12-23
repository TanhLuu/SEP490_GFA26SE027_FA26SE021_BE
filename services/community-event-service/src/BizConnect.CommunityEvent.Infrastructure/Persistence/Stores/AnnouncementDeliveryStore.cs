using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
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
using BizConnect.CommunityEvent.Application.Features.Announcements;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class AnnouncementDeliveryStore(CommunityEventDbContext db) : IAnnouncementDeliveryStore, Application.Features.Notices.INoticeDeliveryStore
{
    private const string Requested = "EventFeeInvoiceRequested";
    private async Task<T> WithMessageAsync<T>(FormattableString sql, bool reuse, Func<OutboxMessage?, Task<T>> work, CancellationToken ct)
    {
        await using var tx = reuse && db.Database.CurrentTransaction is not null ? null : await db.Database.BeginTransactionAsync(ct);
        var message = await db.OutboxMessages.FromSqlInterpolated(sql).SingleOrDefaultAsync(ct);
        if (message is null)
            return await work(null);
        var result = await work(message);
        await db.SaveChangesAsync(ct);
        if (tx is not null)
            await tx.CommitAsync(ct);
        return result;
    }

    public Task<T> WithEventAnnouncementAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => WithMessageAsync($"""
            SELECT * FROM outbox_messages WHERE event_type IN ({EventAnnouncements.Published}, {EventAnnouncements.RegistrationOpened})
            AND (status = {OutboxStatus.PENDING.ToString()} OR (status = {OutboxStatus.FAILED.ToString()}
                 AND last_error IS DISTINCT FROM {EventAnnouncements.Invalid} AND (next_attempt_at IS NULL OR next_attempt_at <= {now})))
            ORDER BY occurred_at, event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """, false, work, ct);

    public async Task<IReadOnlyList<OutboxMessage>> LockPublicationsAsync(Guid eventId, CancellationToken ct)
    {
        // Read again once the locks are held: the step waited for may have added batches.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM outbox_messages WHERE event_type = {EventAnnouncements.Published} AND aggregate_id = {eventId} ORDER BY occurred_at, event_id FOR UPDATE", ct);
        return await db.OutboxMessages.AsNoTracking().Where(m => m.EventType == EventAnnouncements.Published && m.AggregateId == eventId).ToArrayAsync(ct);
    }

    public Task<T> WithArticleAnnouncementAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => WithMessageAsync($"""
            SELECT * FROM outbox_messages WHERE event_type = 'CommunityArticlePublished'
            AND (status = {OutboxStatus.PENDING.ToString()} OR (status = {OutboxStatus.FAILED.ToString()} AND next_attempt_at <= {now}))
            ORDER BY occurred_at,event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """, true, work, ct);
    public Task<T> WithNoticeDeliveryAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => WithMessageAsync($"""
            SELECT * FROM outbox_messages WHERE event_type IN ({Application.Features.Notices.NoticeMessages.Sent}, {Application.Features.Notices.NoticeMessages.Reminder})
            AND (status = {OutboxStatus.PENDING.ToString()} OR (status = {OutboxStatus.FAILED.ToString()} AND next_attempt_at <= {now}))
            ORDER BY occurred_at,event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """, true, work, ct);
    public Task<T> WithSurveyAnnouncementAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => WithMessageAsync($"""
            SELECT o.* FROM outbox_messages o
            JOIN surveys s ON s.survey_id = o.aggregate_id
            WHERE o.event_type = 'CommunitySurveyOpened'
              AND (s.status <> {SurveyStatus.OPEN.ToString()} OR s.opens_at IS NULL OR s.opens_at <= {now})
              AND (o.status = {OutboxStatus.PENDING.ToString()} OR (o.status = {OutboxStatus.FAILED.ToString()} AND o.next_attempt_at <= {now}))
            ORDER BY o.occurred_at,o.event_id LIMIT 1 FOR UPDATE OF o SKIP LOCKED
            """, false, work, ct);
    public Task<T> WithLifecycleNoticeAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) => WithMessageAsync($"""
            SELECT * FROM outbox_messages WHERE event_type = 'CommunityLifecycleNotice'
            AND (payload::jsonb ->> 'NotBefore')::timestamptz <= {now}
            AND (status = {OutboxStatus.PENDING.ToString()} OR (status = {OutboxStatus.FAILED.ToString()} AND next_attempt_at <= {now}))
            ORDER BY occurred_at,event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """, false, work, ct);
    public Task<bool> NewerEventChangeAsync(Guid eventId, string kind, Guid original, DateTimeOffset changedAt, CancellationToken ct) => db.Database.SqlQuery<bool>($"""
            SELECT EXISTS (SELECT 1 FROM outbox_messages WHERE event_type = {CommunityLifecycleMessages.Kind} AND aggregate_id = {eventId}
            AND payload -> 'Condition' ->> 'Kind' = {kind} AND payload ->> 'OriginalEventId' <> {original.ToString("D")}
            AND (payload ->> 'NotBefore')::timestamptz > {changedAt.ToUniversalTime()}) AS "Value"
            """).SingleAsync(ct);
    public Task<T> WithFeeRequestAsync<T>(DateTimeOffset now, Guid? request, int MaxAttempts, Func<OutboxMessage?, Task<T>> work, CancellationToken ct)
    {
        if (request is { } requestId)
            return WithMessageAsync($"""
        SELECT * FROM outbox_messages WHERE event_id = {requestId} AND event_type = {Requested}
        AND status = {OutboxStatus.PENDING.ToString()} FOR UPDATE SKIP LOCKED
        """, false, work, ct);
        return WithMessageAsync($"""
            SELECT * FROM outbox_messages WHERE event_type = {Requested}
            AND (status = {OutboxStatus.PENDING.ToString()} OR (status = {OutboxStatus.FAILED.ToString()} AND retry_count < {MaxAttempts}
                 AND occurred_at + make_interval(secs => 15 * (power(2, retry_count) - 1)) <= {now}))
            ORDER BY occurred_at, event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """, false, work, ct);
    }

    public Task<Event?> LockFeeEventAsync(Guid tenant, Guid id, CancellationToken ct) => db.Events.FromSqlInterpolated($"SELECT * FROM events WHERE event_id = {id} AND tenant_id = {tenant} FOR UPDATE").SingleOrDefaultAsync(ct);
    public async Task<IReadOnlyList<PendingEventFee>> PendingFeesAsync(int batch, CancellationToken ct) => await (
        from r in db.EventRegistrations.AsNoTracking()join e in db.Events.AsNoTracking()on r.EventId equals e.EventId
        where r.Status == EventRegistrationStatus.PENDING_PAYMENT && r.BillingInvoiceId != null && e.Status != EventStatus.CANCELLING && e.Status != EventStatus.CANCELLED
        orderby EF.Functions.Random() // another order every sweep: unanswered fees never keep hiding the ones behind them
        select new PendingEventFee(e.TenantId, r.EventId, r.RegistrationId, r.AccountId, r.CompanyId, r.BillingInvoiceId, r.RegisteredAt)).Take(batch).ToListAsync(ct);
    public Task<Guid[]> VotingMembersAsync(Guid session, Guid? after, int take, CancellationToken ct, bool pendingOnly = false) => db.VoteEligibilities.Where(e => e.VotingSessionId == session && (after == null || e.MembershipId.CompareTo(after.Value) > 0) && (!pendingOnly || db.VoteParticipations.Any(p => p.VoteEligibilityId == e.VoteEligibilityId && !p.HasVoted))).OrderBy(e => e.MembershipId).Take(take).Select(e => e.MembershipId).ToArrayAsync(ct);
    public Task<Guid[]> SurveyRespondentsAsync(Guid survey, Guid[] companies, CancellationToken ct) => db.SurveyParticipations.Where(p => p.SurveyId == survey && companies.Contains(p.CompanyId)).Select(p => p.CompanyId).ToArrayAsync(ct);
}
