using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshMemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

public sealed class EngagementMemberRefreshTests
{
    [Theory]
    [InlineData(6, false, "NEW_MEMBER")]
    [InlineData(6, true, "ALREADY_RENEWED")]
    [InlineData(7, false, null)]
    public void RenewalTakesPrecedenceOverObservationPeriod(int age, bool renewed, string? reason)
    {
        var signals = new MemberSignals(Guid.NewGuid(), 0, null, null, null, 0, 12, renewed, MembershipDays: age);
        Assert.Equal(reason, EngagementFlagRules.Decided(signals)?.Reason);
    }

    [Theory]
    [InlineData(null, null, null, null, "NO_APPLICABLE_ACTIVITY")]
    [InlineData(null, null, null, 0, "CONNECTIONS_ONLY")]
    [InlineData(null, null, null, 5, "CONNECTIONS_ONLY")]
    [InlineData(0, null, null, 5, null)]
    [InlineData(null, 0, null, 0, null)]
    [InlineData(null, null, 0, 0, null)]
    public void ConnectionsAloneAreNotEvidenceOfRenewal(int? events, int? community, int? posts, int? connections, string? reason)
    {
        var signals = new MemberSignals(Guid.NewGuid(), events, community, posts, connections, 0, 20, false);
        Assert.Equal(reason, EngagementFlagRules.Decided(signals)?.Reason);
        if (reason == EngagementFlagRules.ConnectionsOnly)
            Assert.Contains("B2B", EngagementFlagText.Decided(reason).Text);
    }

    [Theory]
    [InlineData(7, 3)]
    [InlineData(8, 2)]
    [InlineData(30, 2)]
    [InlineData(31, 1)]
    [InlineData(null, 1)]
    public void CarePriorityIsSeparateFromRisk(int? days, int priority)
    {
        var flag = new EngagementFlagView(EngagementClassification.NEEDS_ATTENTION, .8, [], [], days, false, TestData.T0);
        Assert.Equal(priority, flag.CarePriority);
        Assert.Equal(0, (flag with { Classification = EngagementClassification.NORMAL }).CarePriority);
    }

    private readonly FakePackagePolicy _policy = new();
    private readonly FakeFacts _facts = new();
    private readonly FakeClassifier _classifier = new();
    private readonly FakeFlagStore _store = new();
    private readonly FakeAlerts _alerts = new();
    private readonly FixedClock _clock = new(TestData.T0);
    private readonly EngagementEvaluation _evaluation;
    private readonly Guid _quiet, _active;

    public EngagementMemberRefreshTests()
    {
        _quiet = _facts.Add([0, 0, 0, 0], [3, 2, 1, 0], TestData.T0.AddDays(10));
        _active = _facts.Add([2, 1, 1, 1], [1, 1, 0, 0], TestData.T0.AddDays(200));
        var earlier = TestData.T0.AddHours(-1);
        _evaluation = new EngagementEvaluation
        {
            EvaluationId = Guid.NewGuid(), TenantId = TestData.Tenant, PeriodDate = EngagementFlagRules.PeriodDate(earlier), EvaluatedAt = earlier
        };
        _store.Evaluations.Add(_evaluation);
        _store.Flags.Add(Flag(_quiet, earlier));
        _store.Flags.Add(Flag(_active, earlier));
    }

    private MemberEngagementFlag Flag(Guid company, DateTimeOffset at) => new()
    {
        FlagId = Guid.NewGuid(), EvaluationId = _evaluation.EvaluationId, TenantId = TestData.Tenant, CompanyId = company, MembershipId = company,
        PeriodDate = EngagementFlagRules.PeriodDate(at), Classification = EngagementClassification.NORMAL, Probability = 0.2m, EvaluatedAt = at
    };

    private EngagementMemberRefresh Refresher(params Guid[] roster) =>
        new(_policy, new FakeRoster((roster.Length == 0 ? [_quiet, _active] : roster).Select(id => new EngagementMember(TestData.Tenant, id, id)).ToArray()),
            _facts, _classifier, _store, _alerts, _clock);

    private Task<EngagementRefreshResult> Refresh(Guid company, TestActor? actor = null) =>
        new RefreshMemberEngagementCommandHandler(actor ?? new TestActor(), Refresher()).Handle(new(TestData.Tenant, company), default);

    private MemberEngagementFlag Latest(Guid company) =>
        _store.Flags.Where(f => f.CompanyId == company).OrderByDescending(f => f.PeriodDate).ThenByDescending(f => f.EvaluatedAt).First();

    [Fact]
    public async Task OnlyThatMemberIsReadAndReclassified()
    {
        var result = await Refresh(_quiet);

        Assert.True(result.Refreshed);
        var quiet = Latest(_quiet);
        Assert.Equal((EngagementClassification.NEEDS_ATTENTION, 0.81m, TestData.T0), (quiet.Classification, quiet.Probability, quiet.EvaluatedAt));
        Assert.Equal(_quiet, Assert.Single(_classifier.Seen).CompanyId);
        Assert.Equal(TestData.T0.AddHours(-1), Latest(_active).EvaluatedAt);
        Assert.Equal(TestData.T0.AddHours(-1), _evaluation.EvaluatedAt);
        Assert.Equal(_evaluation.EvaluationId, quiet.EvaluationId);
    }

    [Fact]
    public async Task AMemberRefreshedWithinThirtySecondsIsKept()
    {
        await Refresh(_quiet);
        _clock.Now = TestData.T0.AddSeconds(20);

        var result = await Refresh(_quiet);

        Assert.False(result.Refreshed);
        Assert.Equal(TestData.T0, result.EvaluatedAt);
        Assert.Equal(1, _classifier.Calls);
    }

    [Fact]
    public async Task AMemberNewlyNeedingAttentionAlertsOnce()
    {
        await Refresh(_quiet);

        Assert.Equal(1, Assert.Single(_alerts.Sent).Count);
        Assert.Equal(Latest(_quiet).FlagId, Assert.Single(_store.Alerted));
    }

    [Fact]
    public async Task ACompanyThatIsNoLongerAMemberIsRefused() =>
        await Expect.Failure(() => new RefreshMemberEngagementCommandHandler(new TestActor(), Refresher(_active))
            .Handle(new(TestData.Tenant, _quiet), default), 404, "MEMBERSHIP_NOT_FOUND");

    [Fact]
    public async Task AnAssociationNeverEvaluatedIsAskedToEvaluateFirst()
    {
        _store.Evaluations.Clear();
        _store.Flags.Clear();

        await Expect.Failure(() => Refresh(_quiet), 409, "ENGAGEMENT_NOT_EVALUATED");
    }

    [Fact]
    public async Task PackageWithoutAnalyticsIsRefused()
    {
        _policy.Disabled = "ADVANCED_ANALYTICS";

        await Expect.Failure(() => Refresh(_quiet), 403, "PACKAGE_CAPABILITY_DISABLED");
        Assert.Equal(0, _classifier.Calls);
    }

    [Fact]
    public async Task OtherAssociationIsRefused()
    {
        await Assert.ThrowsAsync<InsightsFailure>(() => Refresh(_quiet, new TestActor { TenantId = Guid.NewGuid() }));

        Assert.Equal(0, _classifier.Calls);
    }

    [Fact]
    public async Task AiAnalysisFirstRefreshesTheMemberThenUsesTheNewClassification()
    {
        var jobs = new FakeNarrativeJobs();

        await new QueueEngagementNarrativeCommandHandler(new TestActor(), jobs, new FakePackagePolicy(), new EngagementNarrativeWakeup(),
                _facts, _store, Refresher())
            .Handle(new QueueEngagementNarrativeCommand(TestData.Tenant, _quiet, Guid.NewGuid()), default);

        Assert.Equal((EngagementClassification.NEEDS_ATTENTION, TestData.T0), (Latest(_quiet).Classification, Latest(_quiet).EvaluatedAt));
        Assert.NotNull(jobs.Prepared);
        // The AI text is written from the facts the refresh just read: three windows, without a fourth read.
        Assert.Equal(3, _facts.Reads);
    }

    [Fact]
    public async Task AiAnalysisReadsTheFactsItselfWhenTheMemberWasJustRefreshed()
    {
        await Refresh(_quiet);
        var readsAfterRefresh = _facts.Reads;
        var jobs = new FakeNarrativeJobs();

        await new QueueEngagementNarrativeCommandHandler(new TestActor(), jobs, new FakePackagePolicy(), new EngagementNarrativeWakeup(),
                _facts, _store, Refresher())
            .Handle(new QueueEngagementNarrativeCommand(TestData.Tenant, _quiet, Guid.NewGuid()), default);

        Assert.NotNull(jobs.Prepared);
        Assert.Equal(readsAfterRefresh + 1, _facts.Reads);
    }

    [Fact]
    public async Task AiAnalysisStillRunsWhenTheRefreshCannot()
    {
        var jobs = new FakeNarrativeJobs();
        _classifier.Down = true;

        await new QueueEngagementNarrativeCommandHandler(new TestActor(), jobs, new FakePackagePolicy(), new EngagementNarrativeWakeup(),
                _facts, _store, Refresher())
            .Handle(new QueueEngagementNarrativeCommand(TestData.Tenant, _quiet, Guid.NewGuid()), default);

        Assert.NotNull(jobs.Prepared);
        Assert.Equal(TestData.T0.AddHours(-1), Latest(_quiet).EvaluatedAt);
    }
}
