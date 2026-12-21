using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshMemberEngagement;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.RefreshMemberEngagement;

/// <summary>
/// "Làm mới dữ liệu" of one member reclassifies only that current member, at most every thirty seconds, inside the
/// association's latest evaluation. It alerts only on the change into "needs attention" and never generates AI text.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RefreshMemberEngagementCommandHandlerTests
{
    private readonly MemberRefreshWorld _world = new();

    private Task<EngagementRefreshResult> Refresh(Guid company, TestActor? actor = null, EngagementMemberRefresh? refresher = null) =>
        new RefreshMemberEngagementCommandHandler(actor ?? new TestActor(), refresher ?? _world.Refresher()).Handle(new(TestData.Tenant, company), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OnlyThatMemberIsReadAndReclassified()
    {
        var result = await Refresh(_world.Quiet);

        Assert.Equal((true, (DateTimeOffset?)TestData.T0), (result.Refreshed, result.EvaluatedAt));
        var quiet = _world.Latest(_world.Quiet);
        Assert.Equal((EngagementClassification.NEEDS_ATTENTION, 0.81m, TestData.T0), (quiet.Classification, quiet.Probability, quiet.EvaluatedAt));
        Assert.Equal(_world.Quiet, Assert.Single(_world.Classifier.Seen).CompanyId);
        // The other member and the association's evaluation time stay as they were.
        Assert.Equal(MemberRefreshWorld.EvaluatedAt, _world.Latest(_world.Active).EvaluatedAt);
        Assert.Equal(MemberRefreshWorld.EvaluatedAt, _world.Evaluation.EvaluatedAt);
        Assert.Equal(_world.Evaluation.EvaluationId, quiet.EvaluationId);
    }

    [Trait("Type", "B")]
    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    public async Task AMemberIsRefreshedAtMostEveryThirtySeconds(int secondsLater, bool refreshed)
    {
        await Refresh(_world.Quiet);
        _world.Clock.Now = TestData.T0.AddSeconds(secondsLater);

        var result = await Refresh(_world.Quiet);

        Assert.Equal(refreshed, result.Refreshed);
        Assert.Equal(refreshed ? 2 : 1, _world.Classifier.Calls);
        if (!refreshed) Assert.Equal(TestData.T0, result.EvaluatedAt);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ClassifierOutageLeavesTheFlagAsItWas()
    {
        _world.Classifier.Down = true;

        await Expect.Failure(() => Refresh(_world.Quiet), 503, "AI_CLASSIFIER_UNAVAILABLE");

        Assert.Equal((EngagementClassification.NORMAL, MemberRefreshWorld.EvaluatedAt),
            (_world.Latest(_world.Quiet).Classification, _world.Latest(_world.Quiet).EvaluatedAt));
        Assert.Empty(_world.Alerts.Sent);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ACompanyThatIsNoLongerAMemberIsRefused()
    {
        await Expect.Failure(() => Refresh(_world.Quiet, refresher: _world.Refresher(_world.Active)), 404, "MEMBERSHIP_NOT_FOUND");

        Assert.Equal(0, _world.Classifier.Calls);
    }
}
