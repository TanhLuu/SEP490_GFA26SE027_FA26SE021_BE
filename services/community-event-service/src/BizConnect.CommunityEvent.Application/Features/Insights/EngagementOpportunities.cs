using BizConnect.CommunityEvent.Domain.Enums;
using System.Linq.Expressions;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Application.Features.Insights;
public static class EngagementOpportunities
{
    public static Expression<Func<Event, bool>> Events(IReadOnlyList<EngagementMembershipPeriod> periods) => Any<Event>(periods, p => e => e.StartsAt < p.End && e.EndsAt > p.Start);
    public static Expression<Func<Survey, bool>> Surveys(IReadOnlyList<EngagementMembershipPeriod> periods) => Any<Survey>(periods, p => s => (s.OpensAt ?? s.CreatedAt) < p.End && (s.ClosesAt == null || s.ClosesAt > p.Start) && s.Audiences.Any(a => a.AudienceType == SurveyAudienceType.ALL_MEMBERS || (a.AudienceType == SurveyAudienceType.MEMBERSHIP_PACKAGE && a.AudienceId == p.PackageId)));
    public static Expression<Func<VotingSession, bool>> Votes(IReadOnlyList<EngagementMembershipPeriod> periods) => Any<VotingSession>(periods, p => s => s.OpensAt < p.End && (s.ClosedAt ?? s.ClosesAt) > p.Start);
    // One predicate keeps counting in the owner database, without duplicate opportunities across overlapping terms.
    private static Expression<Func<T, bool>> Any<T>(IReadOnlyList<EngagementMembershipPeriod> periods, Func<EngagementMembershipPeriod, Expression<Func<T, bool>>> predicate)
    {
        var parameter = Expression.Parameter(typeof(T), "item");
        Expression body = Expression.Constant(false);
        foreach (var period in periods)
        {
            var part = predicate(period);
            body = Expression.OrElse(body, new Parameter(part.Parameters[0], parameter).Visit(part.Body)!);
        }

        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    private sealed class Parameter(ParameterExpression original, ParameterExpression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == original ? replacement : base.VisitParameter(node);
    }
}
