using BizConnect.InsightsAudit.Domain.Rules;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

public sealed class EngagementRefreshRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 8, 30, 0, TimeSpan.Zero);

    [Fact]
    public void NeverEvaluatedIsDue() => Assert.True(EngagementFlagRules.DataRefreshDue(null, Now));

    [Theory]
    [InlineData(0, false)]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(600, true)]
    public void DataRefreshesAtMostEveryThirtySeconds(int secondsAgo, bool due) =>
        Assert.Equal(due, EngagementFlagRules.DataRefreshDue(Now.AddSeconds(-secondsAgo), Now));

    [Fact]
    public void ManualReevaluationKeepsItsTenMinuteSpacing() =>
        Assert.Equal(TimeSpan.FromMinutes(10), EngagementFlagRules.MinimumRerunInterval);

    [Theory]
    // Some associations classified: the run is done even if others were unavailable.
    [InlineData(3, 2, true)]
    // Nothing unavailable (for example every association lacks the package): done.
    [InlineData(0, 0, true)]
    // Stack still starting: nothing classified, sources unavailable -> retry on the next poll.
    [InlineData(0, 63, false)]
    public void RunCompletesUnlessEverythingWasUnavailable(int classified, int unavailable, bool completes) =>
        Assert.Equal(completes, EngagementScheduleRules.CompletesRun(classified, unavailable));
}
