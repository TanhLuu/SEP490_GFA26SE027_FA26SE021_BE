using System.Data;
using BizConnect.CommunityEvent.Application.Features.Insights;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadMemberOpportunities;
using BizConnect.CommunityEvent.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
// Published titles and dates only; whether the company answered is read from participation receipts, never from answers or ballots.
public sealed class MemberOpportunityStore(CommunityEventDbContext db) : IMemberOpportunityStore
{
    public async Task<MemberOpenOpportunities> ReadAsync(ReadMemberOpportunitiesQuery r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var now = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
        var (tenant, company, take) = (r.Tenant, r.Company, ReadMemberOpportunitiesQuery.Take);
        var until = now + ReadMemberOpportunitiesQuery.Horizon;
        var packages = r.PackageIds.ToArray();
        var events = await db.Events.AsNoTracking()
            .Where(e => e.TenantId == tenant && (e.Status == EventStatus.PUBLISHED || e.Status == EventStatus.OPEN)
                && e.StartsAt > now && e.StartsAt <= until && (e.RegistrationClosesAt == null || e.RegistrationClosesAt > now)
                && !db.EventRegistrations.Any(x => x.EventId == e.EventId && x.CompanyId == company && x.Status != EventRegistrationStatus.CANCELLED))
            .OrderBy(e => e.StartsAt).Take(take)
            .Select(e => new MemberOpenItem(e.EventId, e.Title, e.StartsAt, e.RegistrationClosesAt)).ToListAsync(ct);
        var surveys = await db.Surveys.AsNoTracking()
            .Where(s => s.TenantId == tenant && s.Status == SurveyStatus.OPEN && (s.OpensAt == null || s.OpensAt <= now)
                && (s.ClosesAt == null || s.ClosesAt > now)
                && s.Audiences.Any(a => a.AudienceType == SurveyAudienceType.ALL_MEMBERS
                    || (a.AudienceType == SurveyAudienceType.MEMBERSHIP_PACKAGE && a.AudienceId != null && packages.Contains(a.AudienceId.Value)))
                && !db.SurveyParticipations.Any(p => p.SurveyId == s.SurveyId && p.CompanyId == company)
                && !db.SurveyResponses.Any(p => p.SurveyId == s.SurveyId && p.CompanyId == company))
            .OrderBy(s => s.ClosesAt == null).ThenBy(s => s.ClosesAt).Take(take)
            .Select(s => new MemberOpenItem(s.SurveyId, s.Title, null, s.ClosesAt)).ToListAsync(ct);
        var votes = r.MembershipId is not { } membership ? [] : await db.VotingSessions.AsNoTracking()
            .Where(v => v.TenantId == tenant && v.Status == VotingSessionStatus.OPEN && v.OpensAt <= now && v.ClosesAt > now
                && db.VoteEligibilities.Any(e => e.VotingSessionId == v.VotingSessionId && e.MembershipId == membership
                    && !db.VoteParticipations.Any(p => p.VoteEligibilityId == e.VoteEligibilityId && p.HasVoted)))
            .OrderBy(v => v.ClosesAt).Take(take)
            .Select(v => new MemberOpenItem(v.VotingSessionId, v.Title, null, v.ClosesAt)).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return new(tenant, company, now, events, surveys, votes);
    }
}
