using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
using BizConnect.CommunityEvent.Domain.Enums;
using System.Data;
using BizConnect.CommunityEvent.Application.Features.Insights;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
// Neither anonymous answers nor ballot choices are read or attributed to a company.
public sealed class EngagementSignalStore(CommunityEventDbContext db) : IEngagementSignalStore
{
    public async Task<EngagementSignalData> ReadAsync(ReadEngagementSignalsQuery r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var captured = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
        var(tenant, company, start, end) = (r.Tenant, r.Company, r.Start, r.End);
        var periods = r.MembershipPeriods ?? [];
        // A check-in at an event the organiser later cancelled is not participation, as it is not an opportunity either.
        var attended = await (
            from a in db.Attendances.AsNoTracking()join reg in db.EventRegistrations on a.RegistrationId equals reg.RegistrationId
            join e in db.Events on a.EventId equals e.EventId
            where reg.EventId == e.EventId && e.TenantId == tenant && reg.CompanyId == company && a.CheckedInAt >= start && a.CheckedInAt < end
                && e.Status != EventStatus.CANCELLING && e.Status != EventStatus.CANCELLED
            select e.EventId).Distinct().CountAsync(ct);
        var surveys = await (
            from response in db.SurveyResponses.AsNoTracking()join survey in db.Surveys on response.SurveyId equals survey.SurveyId
            where survey.TenantId == tenant && !survey.AnonymousResponse && survey.Status != SurveyStatus.CANCELLED && response.CompanyId == company && response.SubmittedAt >= start && response.SubmittedAt < end
            select survey.SurveyId).Distinct().CountAsync(ct);
        // Only participation receipts are joined. Ballot and option tables are deliberately absent.
        var votes = await (
            from p in db.VoteParticipations.AsNoTracking()join eligibility in db.VoteEligibilities on p.VoteEligibilityId equals eligibility.VoteEligibilityId
            join session in db.VotingSessions on eligibility.VotingSessionId equals session.VotingSessionId
            where session.TenantId == tenant && session.Status != VotingSessionStatus.CANCELLED && eligibility.MembershipId == r.MembershipId && p.HasVoted && p.VotedAt >= start && p.VotedAt < end
            select session.VotingSessionId).Distinct().CountAsync(ct);
        var eventOpportunities = await db.Events.AsNoTracking().Where(EngagementOpportunities.Events(periods)).CountAsync(e => e.TenantId == tenant && e.Status != EventStatus.DRAFT && e.Status != EventStatus.CANCELLING && e.Status != EventStatus.CANCELLED, ct);
        var surveyOpportunities = await db.Surveys.AsNoTracking().Where(EngagementOpportunities.Surveys(periods)).CountAsync(s => s.TenantId == tenant && !s.AnonymousResponse && (s.Status == SurveyStatus.OPEN || s.Status == SurveyStatus.CLOSED), ct);
        var votingOpportunities = await db.VotingSessions.AsNoTracking().Where(EngagementOpportunities.Votes(periods)).CountAsync(s => s.TenantId == tenant && s.Status != VotingSessionStatus.DRAFT && s.Status != VotingSessionStatus.CANCELLED && db.VoteEligibilities.Any(e => e.VotingSessionId == s.VotingSessionId && e.MembershipId == r.MembershipId), ct);
        await tx.CommitAsync(ct);
        return new(captured, attended, surveys, votes, eventOpportunities, surveyOpportunities, votingOpportunities);
    }
}
