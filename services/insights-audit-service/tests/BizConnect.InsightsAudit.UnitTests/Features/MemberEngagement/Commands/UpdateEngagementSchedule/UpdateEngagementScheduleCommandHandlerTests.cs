using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSchedule;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.UpdateEngagementSchedule;

/// <summary>
/// The schedule and the alert threshold shared by every association are the Super Admin's decision, made on the version
/// read. No threshold means the one suggested by training; a chosen one stays within 5–95% and is rounded.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateEngagementScheduleCommandHandlerTests
{
    private readonly FakeScheduleStore _store = new();

    private Task<EngagementScheduleView> Update(double? threshold, int version = 1, TestActor? actor = null) =>
        new UpdateEngagementScheduleCommandHandler(actor ?? TestActor.SuperAdmin(), _store, new FixedClock(TestData.T0))
            .Handle(new(new(true, 48, 3, version, threshold)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ScheduleAndRoundedThresholdAreSavedTogether()
    {
        var view = await Update(0.336);

        Assert.Equal((true, 48, 3, (double?)0.34, 2), (view.Enabled, view.IntervalHours, view.RunAtHour, view.Threshold, view.Version));
        Assert.Equal((0.34m, 1), (_store.Row.Threshold, _store.Saves));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task NoThresholdReturnsToTheOneSuggestedByTraining()
    {
        _store.Row.Threshold = 0.3m;

        Assert.Null((await Update(null)).Threshold);
        Assert.Null(_store.Row.Threshold);
    }

    [Trait("Type", "B")]
    [Theory]
    [InlineData(0.04, false)]
    [InlineData(0.05, true)]
    [InlineData(0.95, true)]
    [InlineData(0.96, false)]
    public async Task ThresholdStaysBetweenFiveAndNinetyFivePercent(double threshold, bool accepted)
    {
        if (accepted) Assert.Equal(threshold, (await Update(threshold)).Threshold);
        else await Expect.Failure(() => Update(threshold), 400, "INVALID_ENGAGEMENT_THRESHOLD");

        Assert.Equal(accepted ? 1 : 0, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ChangeBasedOnAnOldVersionIsRejected()
    {
        await Expect.Failure(() => Update(0.3, version: 0), 409, "SCHEDULE_VERSION_CONFLICT");

        Assert.Equal((null, 0), (_store.Row.Threshold, _store.Saves));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AssociationAdministratorCannotChangeThePlatformThreshold()
    {
        await Expect.Failure(() => Update(0.3, actor: new TestActor()), 403, "FORBIDDEN");

        Assert.Equal(0, _store.Saves);
    }
}
