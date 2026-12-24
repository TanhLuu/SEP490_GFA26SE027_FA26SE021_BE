using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.EvaluateEngagementFlags;

/// <summary>
/// The association-wide classification. Members the model need not see are decided by rule, the others are classified
/// with the platform's shared threshold, an unavailable member keeps its earlier flag, and only members newly needing
/// attention are alerted. A missing model collects facts without inventing a prediction.
/// </summary>
[Trait("Scope", "Core")]
public sealed class EvaluateEngagementFlagsCommandHandlerTests
{
    private readonly FakePackagePolicy _policy = new();
    private readonly FakeFacts _facts = new();
    private readonly FakeClassifier _classifier = new();
    private readonly FakeFlagStore _store = new();
    private readonly FakeAlerts _alerts = new();
    private readonly FakeScheduleStore _settings = new();
    private readonly FixedClock _clock = new(TestData.T0);

    private EvaluateEngagementFlagsCommandHandler Handler(IEngagementClassifier? model = null) =>
        new(_policy, new FakeRoster(Roster(_facts)), _facts, model ?? _classifier, _store, _alerts, _clock, _settings);
    private Task<EngagementEvaluationResult> Run(IEngagementClassifier? model = null) => Handler(model).Handle(new(TestData.Tenant), default);
    private static EngagementMember[] Roster(FakeFacts facts) => facts.Members.Keys.Select(id => new EngagementMember(TestData.Tenant, id, id)).ToArray();
    private Guid Quiet() => _facts.Add([0, 0, 0, 0], [3, 2, 1, 0], TestData.T0.AddDays(10));
    private Guid Active() => _facts.Add([2, 1, 1, 1], [1, 1, 0, 0], TestData.T0.AddDays(200));

    private sealed class MissingModel : IEngagementClassifier
    {
        public Task<ClassificationBatch> ClassifyAsync(Guid tenant, IReadOnlyList<MemberSignals> members, double? threshold, CancellationToken ct) =>
            throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_MODEL_NOT_READY");
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ClassifiesEveryMemberAndAlertsTheNewlyFlaggedOnce()
    {
        var quiet = Quiet();
        Active();
        _settings.Row.Threshold = 0.35m;

        var result = await Run();

        Assert.Equal(0.35, _classifier.Threshold);
        Assert.Equal((2, 1, 0, 0, 1, "renewal-test"),
            (result.Members, result.NeedsAttention, result.InsufficientData, result.Skipped, result.NewlyFlagged, result.ModelVersion));
        var evaluation = Assert.Single(_store.Evaluations);
        Assert.Equal((TestData.T0, 2, 1), (evaluation.EvaluatedAt, evaluation.Members, evaluation.NeedsAttention));
        var flagged = Assert.Single(_store.Flags, f => f.Classification == EngagementClassification.NEEDS_ATTENTION);
        Assert.Equal((quiet, 0.81m, evaluation.EvaluationId), (flagged.CompanyId, flagged.Probability, flagged.EvaluationId));
        var alert = Assert.Single(_alerts.Sent);
        Assert.Equal((1, "Công ty " + quiet.ToString()[..4]), (alert.Count, Assert.Single(alert.Names)));
        Assert.Equal(flagged.FlagId, Assert.Single(_store.Alerted));
    }

    [Trait("Type", "B")]
    [Theory]
    [InlineData(6, false, EngagementClassification.INSUFFICIENT_DATA, "NEW_MEMBER")]
    // A renewed member is fine even inside the first week.
    [InlineData(6, true, EngagementClassification.NORMAL, "ALREADY_RENEWED")]
    // From the seventh day the model decides.
    [InlineData(7, false, EngagementClassification.NEEDS_ATTENTION, null)]
    public async Task RenewalTakesPrecedenceOverTheObservationPeriod(int daysAsMember, bool renewed, EngagementClassification expected, string? reason)
    {
        var company = _facts.Add([0, 0, 0, 0], [0, 0, 0, 0], TestData.T0.AddDays(20), renewed);
        _facts.Joined[company] = TestData.T0.AddDays(-daysAsMember);

        await Run();

        var flag = Assert.Single(_store.Flags);
        Assert.Equal(expected, flag.Classification);
        if (reason is null)
            Assert.Equal(company, Assert.Single(_classifier.Seen).CompanyId);
        else
        {
            // Decided by rule: the model is not asked and no likelihood is claimed.
            Assert.Empty(_classifier.Seen);
            Assert.Null(flag.Probability);
            Assert.Equal(reason, Assert.Single(EngagementFlagJson.Reasons(flag.ReasonsJson)).Code);
        }
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ClassifierOutageSavesNothing()
    {
        Quiet();
        _classifier.Down = true;

        await Expect.Failure(() => Run(), 503, "AI_CLASSIFIER_UNAVAILABLE");

        Assert.Empty(_store.Evaluations);
        Assert.Empty(_store.Flags);
        Assert.Empty(_alerts.Sent);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task MissingQualifiedModelStillCollectsFactsWithoutClaimingAPrediction()
    {
        Quiet();

        var result = await Run(new MissingModel());

        Assert.Equal((1, 0, 1, 0, null), (result.Members, result.NeedsAttention, result.InsufficientData, result.Skipped, result.ModelVersion));
        var flag = Assert.Single(_store.Flags);
        Assert.Null(flag.Probability);
        Assert.Equal(6, EngagementFlagJson.Features(flag.FeaturesJson)!.PreviousTotal);
        Assert.Equal("MODEL_NOT_READY", Assert.Single(EngagementFlagJson.Reasons(flag.ReasonsJson)).Code);
        Assert.Empty(_alerts.Sent);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task FailedAlertKeepsTheSavedFlags()
    {
        Quiet();
        _alerts.Down = true;

        var result = await Run();

        // The alert is not retried; the page still lists the member.
        Assert.Equal(1, result.NewlyFlagged);
        Assert.Single(_store.Flags);
        Assert.Empty(_store.Alerted);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PackageWithoutAnalyticsIsRefusedBeforeAnyRead()
    {
        Quiet();
        _policy.Disabled = "ADVANCED_ANALYTICS";

        await Expect.Failure(() => Run(), 403, "PACKAGE_CAPABILITY_DISABLED");

        Assert.Equal((0, 0), (_facts.Reads, _classifier.Calls));
        Assert.Empty(_store.Evaluations);
    }
}
