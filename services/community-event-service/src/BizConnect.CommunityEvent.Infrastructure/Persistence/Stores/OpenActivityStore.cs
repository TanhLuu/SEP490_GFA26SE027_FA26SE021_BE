using BizConnect.CommunityEvent.Application.Features.Insights;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadOpenActivities;
using BizConnect.CommunityEvent.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
/// <summary>
/// The nearest events, surveys and votes one member can still join. Only titles and dates leave the service.
/// Anonymous surveys are left out: naming one as unanswered would tell who has answered it.
/// </summary>
public sealed class OpenActivityStore(CommunityEventDbContext db, TimeProvider clock) : IOpenActivityStore
{
    private const int PerKind = 3;

    public async Task<IReadOnlyList<OpenActivity>> ReadAsync(ReadOpenActivitiesQuery r, CancellationToken ct)
    {
        var (tenant, company, membership, now) = (r.Tenant, r.Company, r.MembershipId, clock.GetUtcNow());
        var events = await db.Events.AsNoTracking()
            .Where(e => e.TenantId == tenant && e.Status == EventStatus.OPEN && e.StartsAt > now
                && (e.RegistrationClosesAt == null || e.RegistrationClosesAt > now)
                && !db.EventRegistrations.Any(x => x.EventId == e.EventId && x.CompanyId == company && x.Status != EventRegistrationStatus.CANCELLED)
                && (e.Capacity == null || db.EventRegistrations.Count(x => x.EventId == e.EventId
                    && (x.Status == EventRegistrationStatus.CONFIRMED || x.Status == EventRegistrationStatus.PENDING_PAYMENT)) < e.Capacity))
            .OrderBy(e => e.StartsAt).ThenBy(e => e.EventId).Take(PerKind)
            .Select(e => new OpenActivity("EVENT", e.Title, e.StartsAt)).ToArrayAsync(ct);
        var surveys = await db.Surveys.AsNoTracking()
            .Where(s => s.TenantId == tenant && s.Status == SurveyStatus.OPEN && !s.AnonymousResponse
                && (s.OpensAt == null || s.OpensAt <= now) && (s.ClosesAt == null || s.ClosesAt > now)
                && s.Audiences.Any(a => a.AudienceType == SurveyAudienceType.ALL_MEMBERS)
                && !db.SurveyResponses.Any(x => x.SurveyId == s.SurveyId && x.CompanyId == company))
            .OrderBy(s => s.ClosesAt == null).ThenBy(s => s.ClosesAt).ThenBy(s => s.SurveyId).Take(PerKind)
            .Select(s => new OpenActivity("SURVEY", s.Title, s.ClosesAt)).ToArrayAsync(ct);
        var votes = await db.VotingSessions.AsNoTracking()
            .Where(s => s.TenantId == tenant && s.Status == VotingSessionStatus.OPEN && s.OpensAt <= now && s.ClosesAt > now
                && db.VoteEligibilities.Any(e => e.VotingSessionId == s.VotingSessionId && e.MembershipId == membership
                    && !db.VoteParticipations.Any(p => p.VoteEligibilityId == e.VoteEligibilityId && p.HasVoted)))
            .OrderBy(s => s.ClosesAt).ThenBy(s => s.VotingSessionId).Take(PerKind)
            .Select(s => new OpenActivity("VOTE", s.Title, s.ClosesAt)).ToArrayAsync(ct);
        return [.. events, .. surveys, .. votes];
    }
}
