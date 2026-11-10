using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using MediatR;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands;

// FN-058-03 Classify members at risk of non-renewal and alert the association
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

    [Fact, UnitCase("FN-058-03", "UTCID01", "N", Pre = "Quiet member (0 activity, 6 the month before, term ends in 10 days), active member, renewed member",
        Input = "evaluate the association", Return = "Quiet NEEDS_ATTENTION with reasons quoting its numbers; active NORMAL; renewed NORMAL without the model")]
    public async Task FN058_03_UTCID01_ClassifiesEachMember()
    {
        var quiet = Quiet(); var active = Active(); var renewed = facts.Add([0, 0, 0, 0], [0, 0, 0, 0], TestData.T0.AddDays(5), renewed: true);

        var result = await Run();

        var flags = store.Flags.ToDictionary(f => f.CompanyId);
        Assert.Equal((EngagementClassification.NEEDS_ATTENTION, EngagementClassification.NORMAL, EngagementClassification.NORMAL),
            (flags[quiet].Classification, flags[active].Classification, flags[renewed].Classification));
        var reasons = EngagementFlagJson.Reasons(flags[quiet].ReasonsJson).Select(r => r.Text).ToArray();
        Assert.Equal(["Hoạt động giảm: 30 ngày trước 6 lượt, 30 ngày qua 0 lượt.", "Kỳ hội viên kết thúc sau 10 ngày."], reasons);
        Assert.Equal("Đã gia hạn kỳ hội viên tiếp theo.", Assert.Single(EngagementFlagJson.Reasons(flags[renewed].ReasonsJson)).Text);
        Assert.DoesNotContain(classifier.Seen, s => s.CompanyId == renewed);
        Assert.Equal((3, 1, "renewal-test"), (result.Members, result.NeedsAttention, result.ModelVersion));
    }

    [Fact, UnitCase("FN-058-03", "UTCID02", "N", Pre = "One member newly needs attention", Input = "evaluate",
        Return = "One in-app alert (count 1, company name) and the flag is marked alerted")]
    public async Task FN058_03_UTCID02_NewlyFlaggedMemberIsAlertedOnce()
    {
        Quiet(); Active();

        var result = await Run();

        var (count, names) = Assert.Single(alerts.Sent);
        Assert.Equal((1, 1, 1), (count, names.Count, result.NewlyFlagged));
        Assert.Single(store.Alerted);
    }

    [Fact, UnitCase("FN-058-03", "UTCID03", "B", Pre = "Member already flagged by yesterday's evaluation", Input = "evaluate again today",
        Return = "Still NEEDS_ATTENTION, no second alert; yesterday's evaluation kept")]
    public async Task FN058_03_UTCID03_StillFlaggedMemberIsNotAlertedAgain()
    {
        Quiet();
        await Run();
        clock.Now = TestData.T0.AddDays(1);

        var result = await Run();

        Assert.Equal((1, 0, 2), (alerts.Sent.Count, result.NewlyFlagged, store.Evaluations.Count));
    }

    [Fact, UnitCase("FN-058-03", "UTCID04", "B", Pre = "Member offered no activity at all in 30 days", Input = "evaluate",
        Return = "INSUFFICIENT_DATA without probability; not sent to the model")]
    public async Task FN058_03_UTCID04_NothingApplicableIsInsufficient()
    {
        var member = facts.Add([0, 0, 0, 0], [0, 0, 0, 0], applies: [false, false, false, false]);

        await Run();

        var flag = Assert.Single(store.Flags);
        Assert.Equal((member, EngagementClassification.INSUFFICIENT_DATA, (decimal?)null, 0), (flag.CompanyId, flag.Classification, flag.Probability, classifier.Calls));
    }

    [Fact, UnitCase("FN-058-03", "UTCID05", "A", Pre = "One member's sources unavailable", Input = "evaluate",
        Return = "That member skipped; the others are classified and saved")]
    public async Task FN058_03_UTCID05_UnavailableMemberIsSkipped()
    {
        Active(); facts.Unavailable.Add(Quiet());

        var result = await Run();

        Assert.Equal((1, 1), (result.Skipped, store.Flags.Count));
    }

    [Fact, UnitCase("FN-058-03", "UTCID06", "A", Pre = "AI classifier (model) unavailable", Input = "evaluate",
        Return = "Nothing saved, previous flags stay", Exception = "InsightsFailure 503 AI_CLASSIFIER_UNAVAILABLE")]
    public async Task FN058_03_UTCID06_ClassifierDownSavesNothing()
    {
        Quiet(); classifier.Down = true;

        await Expect.Failure(Run, 503, "AI_CLASSIFIER_UNAVAILABLE");
        Assert.Empty(store.Evaluations);
    }

    [Fact, UnitCase("FN-058-03", "UTCID07", "A", Pre = "Association package without ADVANCED_ANALYTICS", Input = "evaluate",
        Return = "Refused before reading any member", Exception = "InsightsFailure 403 PACKAGE_CAPABILITY_DISABLED")]
    public async Task FN058_03_UTCID07_PackageWithoutAnalyticsIsRefused()
    {
        Quiet(); policy.Disabled = "ADVANCED_ANALYTICS";

        await Expect.Failure(Run, 403, "PACKAGE_CAPABILITY_DISABLED");
        Assert.Equal(0, classifier.Calls);
    }

    [Fact, UnitCase("FN-058-03", "UTCID08", "A", Pre = "Notification service down", Input = "evaluate with a newly flagged member",
        Return = "Flags saved, flag not marked alerted")]
    public async Task FN058_03_UTCID08_AlertFailureKeepsFlags()
    {
        Quiet(); alerts.Down = true;

        await Run();

        Assert.Equal((1, 0), (store.Flags.Count, store.Alerted.Count));
    }

    private RequestEngagementEvaluationCommandHandler Rerun(TestActor actor) => new(actor, store, new DirectSender(Handler()), clock);

    [Fact, UnitCase("FN-058-03", "UTCID09", "B", Pre = "Evaluated 9 minutes ago", Input = "association admin asks to evaluate again",
        Return = "Refused", Exception = "InsightsFailure 429 ENGAGEMENT_EVALUATION_TOO_SOON")]
    public async Task FN058_03_UTCID09_RerunTooSoonIsRefused()
    {
        Quiet();
        await Run();
        clock.Now = TestData.T0.AddMinutes(9);

        await Expect.Failure(() => Rerun(new TestActor()).Handle(new(TestData.Tenant), default), 429, "ENGAGEMENT_EVALUATION_TOO_SOON");
    }

    [Fact, UnitCase("FN-058-03", "UTCID10", "N", Pre = "Evaluated 10 minutes ago", Input = "association admin asks to evaluate again",
        Return = "Evaluated again; same-day evaluation replaced")]
    public async Task FN058_03_UTCID10_RerunAfterIntervalReplacesTheDay()
    {
        Quiet();
        await Run();
        clock.Now = TestData.T0.AddMinutes(10);

        await Rerun(new TestActor()).Handle(new(TestData.Tenant), default);

        Assert.Equal((2, 1), (classifier.Calls, store.Evaluations.Count));
    }

    [Fact, UnitCase("FN-058-03", "UTCID11", "A", Pre = "Super Admin", Input = "evaluate an association again",
        Return = "Refused: member support is the association's job", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_03_UTCID11_SuperAdminCannotRerun() =>
        Expect.Failure(() => Rerun(TestActor.SuperAdmin().With("INSIGHTS_REPORT_READ")).Handle(new(TestData.Tenant), default), 403, "FORBIDDEN");

    [Fact, UnitCase("FN-058-03", "UTCID12", "N", Pre = "Quiet member ending in 10 days, active member, one member never evaluated",
        Input = "dashboard: filter NEEDS_ATTENTION; summary", Return = "Only the quiet member listed; summary 3 members, 1 attention, 1 expiring, 1 active, 1 not evaluated")]
    public async Task FN058_03_UTCID12_DashboardFiltersAndSummarises()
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

    [Fact, UnitCase("FN-058-03", "UTCID13", "B", Pre = "Association admin", Input = "dashboard sort 'score'", Return = "Rejected",
        Exception = "InsightsFailure 400 INVALID_FILTER")]
    public Task FN058_03_UTCID13_UnknownSortIsRejected() =>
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
