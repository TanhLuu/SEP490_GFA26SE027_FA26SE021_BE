using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshEngagementFlags;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.RefreshEngagementFlags;

/// <summary>
/// "Làm mới dữ liệu" of the whole association reclassifies at most every thirty seconds. An association runs one
/// refresh at a time and the service a limited number; a refresh that cannot start keeps the last result.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RefreshEngagementFlagsCommandHandlerTests
{
    private readonly FakeFlagStore _flags = new();

    private void EvaluatedAgo(TimeSpan ago) =>
        _flags.Evaluations.Add(new EngagementEvaluation { EvaluationId = Guid.NewGuid(), TenantId = TestData.Tenant, EvaluatedAt = TestData.T0 - ago });

    private Task<EngagementRefreshResult> Refresh(FakeSender sender, EngagementRefreshGate gate, TestActor? actor = null) =>
        new RefreshEngagementFlagsCommandHandler(actor ?? new TestActor(), _flags, sender, new FixedClock(TestData.T0), gate)
            .Handle(new(TestData.Tenant), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RefreshClassifiesEveryMemberAndReportsTheCounts()
    {
        var sender = new FakeSender();

        var result = await Refresh(sender, new EngagementRefreshGate());

        Assert.Equal((true, (DateTimeOffset?)TestData.T0), (result.Refreshed, result.EvaluatedAt));
        Assert.Same(FakeSender.Result, result.Evaluation);
        Assert.Equal(TestData.Tenant, Assert.IsType<EvaluateEngagementFlagsCommand>(Assert.Single(sender.Sent)).TenantId);
    }

    [Trait("Type", "B")]
    [Theory]
    [InlineData(29, false)]
    // Allowed although the ten-minute spacing of a manual reevaluation has not passed.
    [InlineData(30, true)]
    public async Task DataRefreshesAtMostEveryThirtySeconds(int secondsAgo, bool refreshed)
    {
        EvaluatedAgo(TimeSpan.FromSeconds(secondsAgo));
        var sender = new FakeSender();

        var result = await Refresh(sender, new EngagementRefreshGate());

        Assert.Equal(refreshed, result.Refreshed);
        Assert.Equal(refreshed ? 1 : 0, sender.Sent.Count);
        if (!refreshed) Assert.Equal(TestData.T0.AddSeconds(-secondsAgo), result.EvaluatedAt);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ARefreshAlreadyRunningForTheAssociationIsNotStartedTwice()
    {
        var gate = new EngagementRefreshGate();
        Assert.True(gate.TryStart(TestData.Tenant));
        var sender = new FakeSender();

        var result = await Refresh(sender, gate);

        Assert.False(result.Refreshed);
        Assert.Empty(sender.Sent);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task FailedEvaluationIsReportedAndReleasesTheAssociation()
    {
        var gate = new EngagementRefreshGate();

        await Expect.Failure(() => Refresh(new FakeSender(new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_UNAVAILABLE")), gate),
            503, "SOURCE_UNAVAILABLE");

        Assert.True(gate.TryStart(TestData.Tenant));
    }
}
