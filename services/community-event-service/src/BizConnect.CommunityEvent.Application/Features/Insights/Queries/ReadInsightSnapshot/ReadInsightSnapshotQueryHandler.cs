using MediatR;
using BizConnect.CommunityEvent.Application.Features.Insights;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightSnapshot;
public sealed class ReadInsightSnapshotQueryHandler(IInsightsStore store) : IRequestHandler<ReadInsightSnapshotQuery, IReadOnlyList<InsightMetric>>
{
    public Task<IReadOnlyList<InsightMetric>> Handle(ReadInsightSnapshotQuery r, CancellationToken ct)
    {
        if (r.Start.Offset != TimeSpan.Zero || r.End.Offset != TimeSpan.Zero || !BizConnect.Time.VietnamTime.IsDayStart(r.Start) || r.End - r.Start != TimeSpan.FromDays(1))
            throw new ArgumentException("Invalid day.");
        return store.InSnapshotAsync<IReadOnlyList<InsightMetric>>(async captured =>
        {
            var current = r.Start <= captured && captured < r.End;
            var rows = new List<InsightMetric>();
            void Add(string code, decimal value) => rows.Add(new("community-event-service", code, r.Tenant, "NONE", null, null, value, r.Start, r.End, captured));
            if (r.Tenant is null)
                throw new ArgumentException("Tenant scope required.");
            var tenant = r.Tenant.Value;
            Add("EVENT_CREATED", await store.CreatedEventsAsync(tenant, r.Start, r.End, ct));
            Add("ATTENDANCE_RECORDED", await store.RecordedAttendanceAsync(tenant, r.Start, r.End, ct));
            Add("SURVEY_RESPONSES", await store.SurveyResponsesAsync(tenant, r.Start, r.End, ct));
            if (current)
            {
                Add("EVENT_TOTAL", await store.TotalEventsAsync(tenant, ct));
                Add("REGISTRATION_CONFIRMED", await store.ConfirmedRegistrationsAsync(tenant, ct));
                Add("CONTENT_PUBLISHED", await store.PublishedArticlesAsync(tenant, ct));
            }

            return rows;
        }, ct);
    }
}
