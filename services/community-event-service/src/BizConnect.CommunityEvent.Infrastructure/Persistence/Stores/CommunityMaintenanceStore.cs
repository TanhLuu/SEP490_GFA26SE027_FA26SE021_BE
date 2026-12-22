using Microsoft.EntityFrameworkCore;
using BizConnect.CommunityEvent.Domain.Rules;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.Features.Maintenance;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class CommunityMaintenanceStore(CommunityEventDbContext db) : ICommunityMaintenanceStore
{
    public async Task<IReadOnlyList<CommunityObjectRef>> DueVotingAsync(DateTimeOffset now, CancellationToken ct) => await db.VotingSessions.AsNoTracking().Where(s => s.Status == VotingSessionStatus.OPEN && (s.ClosesAt <= now || s.EligibilitySnapshottedAt == null && s.OpensAt <= now)).OrderBy(s => s.OpensAt).ThenBy(s => s.VotingSessionId).Select(s => new CommunityObjectRef(s.TenantId, s.VotingSessionId)).ToArrayAsync(ct);
    public async Task<IReadOnlyList<CommunityObjectRef>> DueEventsAsync(DateTimeOffset now, CancellationToken ct) => await db.Events.AsNoTracking().Where(e => e.Status == EventStatus.CANCELLING || e.Status == EventStatus.CLOSED && (e.EndsAt <= now && !db.AdminActivities.Any(a => a.TenantId == e.TenantId && a.ResourceId == e.EventId && a.Action == EventOutcomes.Pending) || db.EventRegistrations.Any(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.WAITLISTED)) || e.Status == EventStatus.PUBLISHED && (e.StartsAt <= now || e.RegistrationOpensAt <= now) || e.Status == EventStatus.OPEN && (e.StartsAt <= now || e.RegistrationClosesAt <= now || (e.Capacity == null || db.EventRegistrations.Count(r => r.EventId == e.EventId && (r.Status == EventRegistrationStatus.CONFIRMED || r.Status == EventRegistrationStatus.PENDING_PAYMENT)) < e.Capacity) && db.EventRegistrations.Any(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.WAITLISTED)) || e.Status != EventStatus.CANCELLED && e.Status != EventStatus.COMPLETED && db.EventRegistrations.Any(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.PENDING_PAYMENT && (r.HoldExpiresAt ?? r.RegisteredAt.AddMinutes(15)) <= now)).OrderBy(e => e.UpdatedAt).Take(100).Select(e => new CommunityObjectRef(e.TenantId, e.EventId)).ToArrayAsync(ct);
    public async Task<IReadOnlyList<CommunityObjectRef>> StartedVotingAsync(DateTimeOffset now, CancellationToken ct) => await db.VotingSessions.AsNoTracking()
        .Where(s => s.Status == VotingSessionStatus.OPEN && s.OpensAt <= now).OrderBy(s => s.OpensAt).ThenBy(s => s.VotingSessionId)
        .Select(s => new CommunityObjectRef(s.TenantId, s.VotingSessionId)).ToArrayAsync(ct);
    public async Task<IReadOnlyList<CommunityReminder>> DueRemindersAsync(DateTimeOffset now, CancellationToken ct)
    {
        var until = now + CommunityReminderRules.Lead;
        var events = await db.Events.AsNoTracking().Where(e => (e.Status == EventStatus.PUBLISHED || e.Status == EventStatus.OPEN || e.Status == EventStatus.CLOSED) && e.ReminderSentAt == null && e.StartsAt > now && e.StartsAt <= until)
            .OrderBy(e => e.StartsAt).Take(50).Select(e => new CommunityReminder("EVENT", e.TenantId, e.EventId, e.Title, e.StartsAt, e.VenueName ?? e.AddressText ?? (e.OnlineUrl == null ? null : "trực tuyến"))).ToListAsync(ct);
        // Filter short windows before limiting the batch so they cannot crowd out eligible reminders.
        var lead = CommunityReminderRules.Lead;
        var voting = await db.VotingSessions.AsNoTracking()
            .Where(s => s.Status == VotingSessionStatus.OPEN && s.ReminderSentAt == null &&
                s.ClosesAt > now && s.ClosesAt <= until && s.EligibilitySnapshottedAt < s.ClosesAt - lead)
            .OrderBy(s => s.ClosesAt).ThenBy(s => s.VotingSessionId).Take(50)
            .Select(s => new CommunityReminder("VOTING_SESSION", s.TenantId, s.VotingSessionId, s.Title, s.ClosesAt, null)).ToListAsync(ct);
        var surveys = await db.Surveys.AsNoTracking()
            .Where(s => s.Status == SurveyStatus.OPEN && s.ReminderSentAt == null && s.OpensAt <= now &&
                s.ClosesAt > now && s.ClosesAt <= until && s.OpensAt < s.ClosesAt - lead)
            .OrderBy(s => s.ClosesAt).ThenBy(s => s.SurveyId).Take(50)
            .Select(s => new CommunityReminder("SURVEY", s.TenantId, s.SurveyId, s.Title, s.ClosesAt!.Value, null)).ToListAsync(ct);
        return [.. events, .. voting, .. surveys];
    }

    public Task<Guid[]> EventRegistrantAccountsAsync(Guid eventId, CancellationToken ct) => db.EventRegistrations.AsNoTracking()
        .Where(r => r.EventId == eventId && (r.Status == EventRegistrationStatus.CONFIRMED || r.Status == EventRegistrationStatus.PENDING_PAYMENT)).Select(r => r.AccountId).Distinct().ToArrayAsync(ct);

    public async Task<bool> RecordReminderAsync(CommunityReminder reminder, OutboxMessage? notice, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var sentAt = now.ToUniversalTime();
        var claimed = reminder.ObjectType switch
        {
            "EVENT" => await db.Events.Where(e => e.EventId == reminder.Id && e.ReminderSentAt == null && e.StartsAt == reminder.At && e.Status != EventStatus.CANCELLING && e.Status != EventStatus.CANCELLED).ExecuteUpdateAsync(u => u.SetProperty(e => e.ReminderSentAt, sentAt), ct),
            "VOTING_SESSION" => await db.VotingSessions.Where(s => s.VotingSessionId == reminder.Id && s.ReminderSentAt == null).ExecuteUpdateAsync(u => u.SetProperty(s => s.ReminderSentAt, sentAt), ct),
            "SURVEY" => await db.Surveys.Where(s => s.SurveyId == reminder.Id && s.ReminderSentAt == null).ExecuteUpdateAsync(u => u.SetProperty(s => s.ReminderSentAt, sentAt), ct),
            _ => throw new ArgumentOutOfRangeException(nameof(reminder))
        };
        if (claimed == 0)
            return false;
        if (notice is not null)
        {
            db.OutboxMessages.Add(notice);
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return true;
    }

    public Task<int> SetSurveyStatusesBeforeAsync(SurveyStatus expected, SurveyStatus target, DateTimeOffset cutoff, CancellationToken ct) => db.Surveys.Where(s => s.Status == expected && s.ClosesAt <= cutoff).ExecuteUpdateAsync(update => update.SetProperty(s => s.Status, target), ct);
}
