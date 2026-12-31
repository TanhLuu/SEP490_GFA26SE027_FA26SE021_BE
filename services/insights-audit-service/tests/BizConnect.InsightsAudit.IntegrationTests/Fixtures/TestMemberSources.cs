using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BizConnect.InsightsAudit.IntegrationTests.Fixtures;

internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 11, 8, 3, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Members, their activity, the trained classifier and the alert, answered without the other services.</summary>
internal sealed class TestSources(Guid tenant, TestClock clock)
    : IEngagementTenantMembers, IEngagementAssessmentFacts, IEngagementClassifier, IEngagementAlerts, IMemberOpenActivities
{
    private readonly Dictionary<Guid, (EngagementMember Member, int? Current, int Previous, bool Renewed)> members = [];
    public HashSet<Guid> Unavailable { get; } = [];
    public List<Guid> Classified { get; } = [];
    public int AlertsSent { get; private set; }

    public void SetCurrent(Guid company, int current) => members[company] = members[company] with { Current = current };

    public Guid Add(int? current, int previous = 0, bool renewed = false)
    {
        var id = Guid.NewGuid();
        members.Add(id, (new(tenant, id, Guid.NewGuid(), $"Member {members.Count + 1}"), current, previous, renewed));
        return id;
    }

    public Task<IReadOnlyList<EngagementMember>> InTenantAsync(Guid tenantId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<EngagementMember>>(members.Values.Select(row => row.Member).ToArray());

    public Task<MemberAssessmentFacts> ReadAsync(Guid tenantId, Guid company, bool financialRead, Guid correlation, CancellationToken ct, DateTimeOffset? windowEnd = null)
    {
        if (Unavailable.Contains(company)) throw new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_UNAVAILABLE");
        var (member, current, previous, renewed) = members[company];
        var end = windowEnd ?? clock.Now;
        var activities = MemberAssessmentContract.Codes.Select(code => code == "EVENTS_ATTENDED"
            ? new MemberActivity(code, windowEnd is null ? current ?? 0 : previous, current is null ? 0 : 10, current is not null)
            : new MemberActivity(code, 0, 0, false)).ToArray();
        return Task.FromResult(new MemberAssessmentFacts(tenantId, company, member.MembershipId, member.CompanyName,
            [], end.AddDays(-30), end, clock.Now.AddDays(10), renewed, null, false, null, null,
            activities));
    }

    public Task<ClassificationBatch> ClassifyAsync(Guid tenantId, IReadOnlyList<MemberSignals> signals, CancellationToken ct)
    {
        Classified.AddRange(signals.Select(signal => signal.CompanyId));
        var model = new EngagementModelView("renewal-test", 0.5, true, clock.Now, 600, new Dictionary<string, double>());
        var rows = signals.Select(signal => signal.CurrentTotal == 0
            ? new ClassifiedMember(signal.CompanyId, EngagementClassification.NEEDS_ATTENTION, 0.81, [new("activity_change", "RAISES", 0.4)])
            : new ClassifiedMember(signal.CompanyId, EngagementClassification.NORMAL, 0.12, [new("events_attended", "LOWERS", -0.5)]));
        return Task.FromResult(new ClassificationBatch(model, rows.ToArray()));
    }

    public List<OpenActivity> Open { get; } = [];
    public Task<IReadOnlyList<OpenActivity>> ReadAsync(Guid tenantId, Guid company, Guid membership, Guid correlation, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<OpenActivity>>(Open);

    public Task NotifyAsync(Guid tenantId, DateOnly period, IReadOnlyList<string> companyNames, int count, CancellationToken ct)
    {
        AlertsSent += count;
        return Task.CompletedTask;
    }

    /// <summary>The host with these answers in place of the calls to the other services.</summary>
    public WebApplicationFactory<Program> Host(IntegrationWebApplicationFactory factory, Action<IServiceCollection>? more = null) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.RemoveAll<IEngagementTenantMembers>();
            services.AddSingleton<IEngagementTenantMembers>(this);
            services.RemoveAll<IEngagementAssessmentFacts>();
            services.AddSingleton<IEngagementAssessmentFacts>(this);
            services.RemoveAll<IEngagementClassifier>();
            services.AddSingleton<IEngagementClassifier>(this);
            services.RemoveAll<IEngagementAlerts>();
            services.AddSingleton<IEngagementAlerts>(this);
            services.RemoveAll<IMemberOpenActivities>();
            services.AddSingleton<IMemberOpenActivities>(this);
            more?.Invoke(services);
        }));
}
