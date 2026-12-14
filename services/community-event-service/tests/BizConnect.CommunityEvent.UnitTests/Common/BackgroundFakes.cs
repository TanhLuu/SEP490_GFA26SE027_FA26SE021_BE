using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Insights;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal sealed class MaintenanceStore : ICommunityMaintenanceStore, ICommunityMaintenanceRunner
{
    public List<CommunityObjectRef> DueVoting { get; } = [];
    public List<CommunityObjectRef> DueEvents { get; } = [];
    public List<Survey> Surveys { get; } = [];
    public List<Guid> Run { get; } = [];
    public Guid? FailedEvent { get; set; }
    public Task<IReadOnlyList<CommunityObjectRef>> DueVotingAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult<IReadOnlyList<CommunityObjectRef>>(DueVoting.ToArray());
    public Task<IReadOnlyList<CommunityObjectRef>> DueEventsAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult<IReadOnlyList<CommunityObjectRef>>(DueEvents.ToArray());
    public Task<int> SetSurveyStatusesBeforeAsync(SurveyStatus expected, SurveyStatus target, DateTimeOffset cutoff, CancellationToken ct) { var rows = Surveys.Where(s => s.Status == expected && s.ClosesAt <= cutoff).ToArray(); foreach (var s in rows) s.Status = target; return Task.FromResult(rows.Length); }
    public List<CommunityReminder> DueReminders { get; } = [];
    public Guid[] Registrants { get; set; } = [];
    public List<(CommunityReminder Reminder, BizConnect.CommunityEvent.Domain.Integration.OutboxMessage? Notice)> Reminded { get; } = [];
    public Task<IReadOnlyList<CommunityReminder>> DueRemindersAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult<IReadOnlyList<CommunityReminder>>(DueReminders.Where(r => Reminded.All(x => x.Reminder != r)).ToArray());
    public Task<Guid[]> EventRegistrantAccountsAsync(Guid eventId, CancellationToken ct) => Task.FromResult(Registrants);
    public Task<bool> RecordReminderAsync(CommunityReminder reminder, BizConnect.CommunityEvent.Domain.Integration.OutboxMessage? notice, DateTimeOffset now, CancellationToken ct) { Reminded.Add((reminder, notice)); return Task.FromResult(true); }
    public Task RunEventAsync(Guid tenant, Guid id, DateTimeOffset now, CancellationToken ct) { Run.Add(id); return id == FailedEvent ? Task.FromException(new ExternalDependencyUnavailableException()) : Task.CompletedTask; }
}
internal sealed class InsightStore : IInsightsStore, IEngagementSignalStore
{
    public EngagementSignalData Engagement { get; set; } = new(TestData.Now, 2, 3, 1, 5, 6, 2);
    public List<InsightEvidenceSource> Evidence { get; } = [];
    public int RequestedTake { get; private set; }
    public Guid? RequestedAfter { get; private set; }
    private Task<IReadOnlyList<InsightEvidenceSource>> EvidencePage(Guid? after, int take) { RequestedAfter = after; RequestedTake = take; return Task.FromResult<IReadOnlyList<InsightEvidenceSource>>(Evidence.Take(take).ToArray()); }
    public Task<IReadOnlyList<InsightEvidenceSource>> EventEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct) => EvidencePage(after, take);
    public Task<IReadOnlyList<InsightEvidenceSource>> AttendanceEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct) => EvidencePage(after, take);
    public Task<EngagementSignalData> ReadAsync(ReadEngagementSignalsQuery request, CancellationToken ct) => Task.FromResult(Engagement);
}
internal sealed class PublicLandingStore : IPublicLandingStore
{
    public PublicLandingContent Content { get; set; } = new(TestData.Tenant, [], [new(Guid.NewGuid(), "Public news", "Summary", TestData.Now)]);
    public (Guid Tenant, int Events, int Articles)? Read { get; private set; }
    public (Guid Tenant, int Page, int Size)? Page { get; private set; }
    public Task<PublicLandingContent> ReadAsync(Guid tenantId, int events, int articles, CancellationToken ct) { Read = (tenantId, events, articles); return Task.FromResult(Content with { Events = Content.Events.Take(events).ToArray(), Articles = Content.Articles.Take(articles).ToArray() }); }
    public Task<PageResult<PublicArticle>> ArticlesAsync(Guid tenantId, int page, int pageSize, CancellationToken ct) { Page = (tenantId, page, pageSize); return Task.FromResult(new PageResult<PublicArticle>(Content.Articles.Skip((page - 1) * pageSize).Take(pageSize).ToArray(), Content.Articles.Count, page, pageSize)); }
}
