using System.Reflection;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class EngagementAutomationTests
{
    private sealed record Actor(Guid? AccountId, Guid? TenantId, string? Role, IReadOnlySet<string> Permissions) : ICurrentActor;
    private static readonly DateTimeOffset Now = new(2026, 10, 14, 8, 0, 0, TimeSpan.Zero);
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }

    private static EngagementPolicyInput Input(params SignalWeightView[] weights) =>
        new(1, 30, 0, 70, 40, 30, true, 24, true, weights.Length == 0 ? [new("EVENTS_ATTENDED", 10, 3)] : weights);

    private static EffectivePolicy Effective(bool auto = true, bool notify = true, int interval = 24, int signals = 1) =>
        new(null, 3, 30, 0, 70, 40, 30, auto, interval, notify,
            Enumerable.Range(0, signals).Select(i => new EffectiveSignal("SIGNAL_" + i, "Tín hiệu " + i, "community-event-service", "POSITIVE", 10, 1)).ToArray());

    [Theory]
    [InlineData(0, 10, 70, 40, 24)]
    [InlineData(367, 10, 70, 40, 24)]
    [InlineData(30, 101, 70, 40, 24)]
    [InlineData(30, 10, 40, 70, 24)]
    [InlineData(30, 10, 70, 40, 0)]
    public void InvalidPolicyValuesAreRejected(int window, decimal baseScore, decimal low, decimal medium, int interval)
    {
        var input = Input() with { WindowDays = window, BaseScore = baseScore, LowThreshold = low, MediumThreshold = medium, AnalysisIntervalHours = interval };
        Assert.Throws<InsightsFailure>(() => EngagementPolicyRules.Validate(input));
    }

    [Fact]
    public void WeightsMustBeUniqueBoundedAndNotAllZero()
    {
        EngagementPolicyRules.Validate(Input());
        foreach (var weights in new[] {
            new SignalWeightView[] { new("A1", 10, 1), new("A1", 5, 1) },
            new SignalWeightView[] { new("A1", 0, 1) },
            new SignalWeightView[] { new("A1", 101, 1) },
            new SignalWeightView[] { new("A1", 10, 0) },
            Enumerable.Range(0, 33).Select(i => new SignalWeightView("A" + i, 1, 1)).ToArray() })
            Assert.Throws<InsightsFailure>(() => EngagementPolicyRules.Validate(Input(weights)));
    }

    [Fact]
    public async Task OnlyTheAssociationAdministratorChangesItsPolicyAndOnlySuperAdminTheDefault()
    {
        var tenant = Guid.NewGuid();
        var store = new PolicyStore();
        EngagementPolicyService Service(string role, Guid? scope, params string[] permissions) =>
            new(new Actor(Guid.NewGuid(), scope, role, permissions.ToHashSet()), store, new SignalSources());

        await Service("ASSOCIATION_ADMIN", tenant, "INSIGHTS_REPORT_READ").Handle(new SaveEngagementPolicy(tenant, Input()), default);
        Assert.Equal(tenant, store.SavedFor);
        await Assert.ThrowsAsync<InsightsFailure>(() => Service("CUSTOM", tenant, "INSIGHTS_REPORT_READ").Handle(new SaveEngagementPolicy(tenant, Input()), default));
        await Assert.ThrowsAsync<InsightsFailure>(() => Service("ASSOCIATION_ADMIN", Guid.NewGuid(), "INSIGHTS_REPORT_READ").Handle(new SaveEngagementPolicy(tenant, Input()), default));
        await Assert.ThrowsAsync<InsightsFailure>(() => Service("ASSOCIATION_ADMIN", tenant, "INSIGHTS_REPORT_READ").Handle(new SaveEngagementPolicy(null, Input()), default));
        await Service("CUSTOM", tenant, "INSIGHTS_REPORT_READ").Handle(new GetEngagementPolicy(tenant), default);
        await Service("SUPER_ADMIN", null, "INSIGHTS_REPORT_READ").Handle(new SaveEngagementPolicy(null, Input()), default);
        Assert.Null(store.SavedFor);
        await Assert.ThrowsAsync<InsightsFailure>(() => Service("ASSOCIATION_ADMIN", tenant, "INSIGHTS_REPORT_READ")
            .Handle(new SaveSignalDefinition("NEW_SIGNAL", new(null, "Tên", null, "iam-service", "POSITIVE", "ACTIVE", 1)), default));
        await Assert.ThrowsAsync<InsightsFailure>(() => Service("SUPER_ADMIN", null)
            .Handle(new SaveSignalDefinition("NEW_SIGNAL", new(null, "Tên", null, "unknown-service", "POSITIVE", "ACTIVE", 1)), default));
        await Service("SUPER_ADMIN", null).Handle(new SaveSignalDefinition("OWNER_SIGNED_IN", new(1, " Tên ", null, "iam-service", "POSITIVE", "ACTIVE", 1)), default);
        Assert.Equal("Tên", store.SignalName);
    }

    [Fact]
    public async Task HighRiskIsNotifiedOnceAndRetriedWhenNotificationFails()
    {
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid();
        var reports = DispatchProxy.Create<IReportingStore, ReportProxy>(); var proxy = (ReportProxy)(object)reports;
        var notifier = new Notifier { Fail = true };
        var runner = new EngagementRiskRunner(reports, new Analyzer("HIGH"), new PolicyStore { Policy = Effective() }, notifier);
        proxy.Pending = true;
        Assert.Equal("APPLIED", await runner.RunAsync(tenant, company, Guid.NewGuid(), default));
        Assert.Equal(1, notifier.Calls); Assert.Equal(0, proxy.Marked);
        notifier.Fail = false;
        await runner.RunAsync(tenant, company, Guid.NewGuid(), default);
        Assert.Equal(2, notifier.Calls); Assert.Equal(1, proxy.Marked);
        proxy.Pending = false;
        await runner.RunAsync(tenant, company, Guid.NewGuid(), default);
        Assert.Equal(2, notifier.Calls);
        proxy.Pending = true;
        await new EngagementRiskRunner(reports, new Analyzer("HIGH"), new PolicyStore { Policy = Effective(notify: false) }, notifier).RunAsync(tenant, company, Guid.NewGuid(), default);
        Assert.Equal(2, notifier.Calls);
    }

    [Fact]
    public async Task CycleFollowsEachAssociationPolicyIntervalAndBoundsTheWork()
    {
        var manual = Guid.NewGuid(); var weekly = Guid.NewGuid(); var daily = Guid.NewGuid();
        var fresh = Guid.NewGuid(); var stale = Guid.NewGuid(); var never = Guid.NewGuid(); var ignored = Guid.NewGuid();
        var members = new Members([
            [new(manual, ignored, Guid.NewGuid()), new(weekly, stale, Guid.NewGuid())],
            [new(daily, fresh, Guid.NewGuid()), new(daily, never, Guid.NewGuid())]]);
        var policies = new PolicyStore { ByTenant = { [manual] = Effective(auto: false), [weekly] = Effective(interval: 168), [daily] = Effective() } };
        var reports = DispatchProxy.Create<IReportingStore, ReportProxy>(); var proxy = (ReportProxy)(object)reports;
        proxy.Last[stale] = Now.AddDays(-8); proxy.Last[fresh] = Now.AddHours(-2);
        var analyzer = new Analyzer("LOW");
        var automation = new EngagementAutomation(members, policies, reports, new EngagementRiskRunner(reports, analyzer, policies, new Notifier()), new Clock());

        var result = await automation.RunCycleAsync(10, 2, default);
        Assert.Equal(new EngagementCycleResult(4, 2, 0, false), result);
        Assert.Equal(new[] { stale, never }, analyzer.Companies);
        Assert.True((await new EngagementAutomation(members, policies, reports, new EngagementRiskRunner(reports, analyzer, policies, new Notifier()), new Clock())
            .RunCycleAsync(1, 2, default)).Truncated);
        analyzer.Fail = true;
        Assert.Equal(2, (await automation.RunCycleAsync(10, 2, default)).Failed);
    }

    private sealed class SignalSources : IEngagementSignalSources { public IReadOnlyCollection<string> Sources => ["iam-service", "community-event-service"]; }

    private sealed class PolicyStore : IEngagementPolicyStore
    {
        public Guid? SavedFor = Guid.Empty; public string? SignalName;
        public EffectivePolicy Policy = Effective();
        public Dictionary<Guid, EffectivePolicy> ByTenant { get; } = [];
        private static EngagementPolicyView View(Guid? tenant) => new(tenant, false, 30, 0, 70, 40, 30, true, 24, true, 1, Now, []);
        public Task<IReadOnlyList<SignalDefinitionView>> SignalsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<SignalDefinitionView>>([]);
        public Task<SignalDefinitionView> SaveSignalAsync(string code, SignalDefinitionInput input, CancellationToken ct)
        { SignalName = input.Name; return Task.FromResult(new SignalDefinitionView(code, input.Name, null, input.SourceService, input.Direction, input.Status, 1, 1)); }
        public Task<EngagementPolicyView> PolicyAsync(Guid? tenant, CancellationToken ct) => Task.FromResult(View(tenant));
        public Task<EngagementPolicyView> SavePolicyAsync(Guid? tenant, EngagementPolicyInput input, Guid actor, CancellationToken ct) { SavedFor = tenant; return Task.FromResult(View(tenant)); }
        public Task<EngagementPolicyView> ResetPolicyAsync(Guid tenant, long expectedVersion, CancellationToken ct) => Task.FromResult(View(tenant));
        public Task<EffectivePolicy> EffectiveAsync(Guid tenant, CancellationToken ct) => Task.FromResult(ByTenant.GetValueOrDefault(tenant, Policy));
    }

    private sealed class Analyzer(string risk) : IEngagementAnalyzer
    {
        public bool Fail; public List<Guid> Companies { get; } = [];
        public Task<AiRiskFact> AnalyzeAsync(Guid tenant, Guid company, Guid correlation, CancellationToken ct)
        {
            if (Fail) throw new InsightsFailure(503, "SOURCE_DEPENDENCY_UNAVAILABLE");
            Companies.Add(company);
            return Task.FromResult(new AiRiskFact(tenant, company, Guid.NewGuid(), risk == "HIGH" ? 10 : 90, risk, "x", Now,
                new RiskPolicyFact("platform:3", 30, 70, 40, "[]")));
        }
    }

    private sealed class Notifier : IHighRiskNotifier
    {
        public bool Fail; public int Calls;
        public Task NotifyAsync(AiRiskFact fact, Guid correlation, CancellationToken ct)
        { Calls++; return Fail ? Task.FromException(new InsightsFailure(503, "NOTIFICATION_UNAVAILABLE")) : Task.CompletedTask; }
    }

    private sealed class Members(EngagementMember[][] pages) : IEngagementMemberSource
    {
        public Task<EngagementMemberPage> ActiveAsync(Guid? after, int size, Guid correlation, CancellationToken ct)
        {
            var index = after is null ? 0 : Array.FindIndex(pages, p => p[^1].MembershipId == after) + 1;
            return Task.FromResult(new EngagementMemberPage(pages[index], index + 1 < pages.Length ? pages[index][^1].MembershipId : null));
        }
    }

    public class ReportProxy : DispatchProxy
    {
        public bool Pending; public int Marked;
        public Dictionary<Guid, DateTimeOffset> Last { get; } = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            nameof(IReportingStore.ApplyRiskAsync) => Task.FromResult(new RiskWrite("APPLIED", Pending)),
            nameof(IReportingStore.MarkHighRiskNotifiedAsync) => MarkAsync(),
            nameof(IReportingStore.LastAnalyzedAsync) => Task.FromResult<IReadOnlyDictionary<Guid, DateTimeOffset>>(
                ((IReadOnlyCollection<Guid>)args![1]!).Where(Last.ContainsKey).ToDictionary(x => x, x => Last[x])),
            _ => throw new InvalidOperationException("Unexpected store call: " + method.Name)
        };
        private Task MarkAsync() { Marked++; return Task.CompletedTask; }
    }
}
