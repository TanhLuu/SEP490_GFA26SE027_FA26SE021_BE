using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using MediatR;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands;

// FN-058-03 Flag members at risk of non-renewal
public sealed class EvaluateEngagementFlagsTests
{
    private readonly FakePackagePolicy policy = new();
    private readonly FakeFacts facts = new();
    private readonly FakeClassifier classifier = new();
    private readonly FakeFlagStore store = new();
    private readonly FakeAlerts alerts = new();
    private readonly FixedClock clock = new(TestData.T0);

    private EvaluateEngagementFlagsCommandHandler Handler() =>
        new(policy, new FakeRoster(facts.Members.Keys.Select(id => new EngagementMember(TestData.Tenant, id, Guid.NewGuid())).ToArray()),
            facts, classifier, store, alerts, clock);
    private Task<EngagementEvaluationResult> Run() => Handler().Handle(new(TestData.Tenant), default);
    private Guid Quiet() => facts.Add([0, 0, 0, 0], [3, 2, 1, 0], TestData.T0.AddDays(10));
    private Guid Active() => facts.Add([2, 1, 1, 1], [1, 1, 0, 0], TestData.T0.AddDays(200));

    [Fact, UnitCase("FN-058-03", "UTCID03", "A", Pre = "One member's sources unavailable", Input = "evaluate",
        Return = "That member skipped; the others are classified and saved")]
    public async Task FN058_03_UTCID03_UnavailableMemberIsSkipped()
    {
        Active(); facts.Unavailable.Add(Quiet());

        var result = await Run();

        Assert.Equal((1, 1), (result.Skipped, store.Flags.Count));
    }

    [Fact, UnitCase("FN-058-03", "UTCID04", "A", Pre = "AI classifier (model) unavailable", Input = "evaluate",
        Return = "Nothing saved, previous flags stay", Exception = "InsightsFailure 503 AI_CLASSIFIER_UNAVAILABLE")]
    public async Task FN058_03_UTCID04_ClassifierDownSavesNothing()
    {
        Quiet(); classifier.Down = true;

        await Expect.Failure(Run, 503, "AI_CLASSIFIER_UNAVAILABLE");
        Assert.Empty(store.Evaluations);
    }

    [Fact]
    public async Task MissingQualifiedModelStillCollectsFactsWithoutClaimingAPrediction()
    {
        var company = Quiet();
        var handler = new EvaluateEngagementFlagsCommandHandler(policy,
            new FakeRoster([new EngagementMember(TestData.Tenant, company, Guid.NewGuid())]),
            facts, new MissingModel(), store, alerts, clock);
        var result = await handler.Handle(new(TestData.Tenant), default);
        Assert.Equal((1, 0, 1, 0), (result.Members, result.NeedsAttention, result.InsufficientData, result.Skipped));
        var flag = Assert.Single(store.Flags);
        Assert.Null(flag.Probability);
        Assert.Equal(6, EngagementFlagJson.Features(flag.FeaturesJson)!.PreviousTotal);
        Assert.Contains(EngagementFlagJson.Reasons(flag.ReasonsJson), r => r.Code == "MODEL_NOT_READY");
        Assert.Empty(alerts.Sent);
    }

    private sealed class MissingModel : IEngagementClassifier
    {
        public Task<ClassificationBatch> ClassifyAsync(Guid tenant, IReadOnlyList<MemberSignals> members, double? threshold, CancellationToken ct) =>
            throw new BizConnect.InsightsAudit.Domain.Rules.InsightsFailure(BizConnect.InsightsAudit.Domain.Rules.InsightsFailureKind.Unavailable, "AI_MODEL_NOT_READY");
    }

    [Fact, UnitCase("FN-058-03", "UTCID05", "A", Pre = "Association package without ADVANCED_ANALYTICS", Input = "evaluate",
        Return = "Refused before reading any member", Exception = "InsightsFailure 403 PACKAGE_CAPABILITY_DISABLED")]
    public async Task FN058_03_UTCID05_PackageWithoutAnalyticsIsRefused()
    {
        Quiet(); policy.Disabled = "ADVANCED_ANALYTICS";

        await Expect.Failure(Run, 403, "PACKAGE_CAPABILITY_DISABLED");
        Assert.Equal(0, classifier.Calls);
    }

    private RequestEngagementEvaluationCommandHandler Rerun(TestActor actor) => new(actor, store, new DirectSender(Handler()), clock);

    [Fact, UnitCase("FN-058-03", "UTCID07", "B", Pre = "Evaluated 9 minutes ago", Input = "association admin asks to evaluate again",
        Return = "Refused", Exception = "InsightsFailure 429 ENGAGEMENT_EVALUATION_TOO_SOON")]
    public async Task FN058_03_UTCID07_RerunTooSoonIsRefused()
    {
        Quiet();
        await Run();
        clock.Now = TestData.T0.AddMinutes(9);

        await Expect.Failure(() => Rerun(new TestActor()).Handle(new(TestData.Tenant), default), 429, "ENGAGEMENT_EVALUATION_TOO_SOON");
    }

    [Fact, UnitCase("FN-058-03", "UTCID01", "N", Pre = "Evaluated 10 minutes ago", Input = "association admin asks to evaluate again",
        Return = "Evaluated again; same-day evaluation replaced")]
    public async Task FN058_03_UTCID01_RerunAfterIntervalReplacesTheDay()
    {
        Quiet();
        await Run();
        clock.Now = TestData.T0.AddMinutes(10);

        await Rerun(new TestActor()).Handle(new(TestData.Tenant), default);

        Assert.Equal((2, 1), (classifier.Calls, store.Evaluations.Count));
    }

    [Fact, UnitCase("FN-058-03", "UTCID06", "A", Pre = "Super Admin", Input = "evaluate an association again",
        Return = "Refused: member support is the association's job", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_03_UTCID06_SuperAdminCannotRerun() =>
        Expect.Failure(() => Rerun(TestActor.SuperAdmin().With("INSIGHTS_REPORT_READ")).Handle(new(TestData.Tenant), default), 403, "FORBIDDEN");

    [Fact, UnitCase("FN-058-03", "UTCID02", "N", Pre = "Quiet member ending in 10 days, active member, one member never evaluated",
        Input = "dashboard: filter NEEDS_ATTENTION; summary", Return = "Only the quiet member listed; summary 3 members, 1 attention, 1 expiring, 1 active, 1 not evaluated")]
    public async Task FN058_03_UTCID02_DashboardFiltersAndSummarises()
    {
        var quiet = Quiet(); var active = Active();
        await Run();
        var rows = new[] { quiet, active, Guid.NewGuid() }.Select(id => new EngagementDashboardRow(id, null, id.ToString(), [], null, [], null, null, false,
            Flag: EngagementDashboard.Flag(store.Flags.SingleOrDefault(f => f.CompanyId == id)))).ToArray();

        var listed = EngagementDashboard.Apply(rows, new(EngagementClassification.NEEDS_ATTENTION, EngagementSort.Attention)).ToArray();
        var summary = EngagementDashboard.Summary(rows, store.Evaluations[0], null);

        Assert.Equal(quiet, Assert.Single(listed).CompanyId);
        Assert.Equal((3, 1, 1, 1, 1, 2), (summary.Members, summary.NeedsAttention, summary.ExpiringSoon, summary.ActiveMembers, summary.NotEvaluated, summary.ActiveMembersPrevious));
    }

    [Fact, UnitCase("FN-058-03", "UTCID08", "B", Pre = "Association admin", Input = "dashboard sort 'score'", Return = "Rejected",
        Exception = "InsightsFailure 400 INVALID_FILTER")]
    public Task FN058_03_UTCID08_UnknownSortIsRejected() =>
        Expect.Failure(() => new GetEngagementRisksQueryHandler(new TestActor(), new FakeRiskStore(), new FakeMembers())
            .Handle(new(TestData.Tenant, 1, 20, new(null, "score")), default), 400, "INVALID_FILTER");

    private sealed class DirectSender(EvaluateEngagementFlagsCommandHandler handler) : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default) =>
            request is EvaluateEngagementFlagsCommand command ? (Task<TResponse>)(object)handler.Handle(command, ct) : throw new NotSupportedException();
        public Task Send<TRequest>(TRequest request, CancellationToken ct = default) where TRequest : IRequest => throw new NotSupportedException();
        public Task<object?> Send(object request, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
