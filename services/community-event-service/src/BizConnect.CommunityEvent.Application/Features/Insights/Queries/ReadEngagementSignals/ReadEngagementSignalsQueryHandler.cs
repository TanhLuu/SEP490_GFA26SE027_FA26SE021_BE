using MediatR;
using BizConnect.CommunityEvent.Application.Features.Insights;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
public sealed class ReadEngagementSignalsQueryHandler(IEngagementSignalStore reader) : IRequestHandler<ReadEngagementSignalsQuery, EngagementSignals>
{
    public async Task<EngagementSignals> Handle(ReadEngagementSignalsQuery r, CancellationToken ct)
    {
        var data = await reader.ReadAsync(r, ct);
        var signals = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["EVENTS_ATTENDED"] = data.Attended,
            ["COMMUNITY_PARTICIPATIONS"] = data.Surveys + data.Votes
        };
        var opportunities = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["EVENTS_ATTENDED"] = Math.Max(data.Attended, data.EventOpportunities),
            ["COMMUNITY_PARTICIPATIONS"] = Math.Max(data.Surveys + data.Votes, data.SurveyOpportunities + data.VotingOpportunities)
        };
        var availability = opportunities.ToDictionary(x => x.Key, x => x.Value > 0, StringComparer.Ordinal);
        return new(r.Tenant, r.Company, r.Start, r.End, data.CapturedAt, signals, r.MembershipId, availability, opportunities);
    }
}
