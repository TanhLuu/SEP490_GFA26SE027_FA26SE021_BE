using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSchedule;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.UpdateEngagementSchedule;

/// <summary>
/// When the classification runs is the Super Admin's decision for every association, made on the version read.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateEngagementScheduleCommandHandlerTests
{
    private readonly FakeScheduleStore _store = new();

    private Task<EngagementScheduleView> Update(int intervalHours = 48, int runAtHour = 3, int version = 1, TestActor? actor = null) =>
        new UpdateEngagementScheduleCommandHandler(actor ?? TestActor.SuperAdmin(), _store, new FixedClock(TestData.T0))
            .Handle(new(new(true, intervalHours, runAtHour, version)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ScheduleIsSavedUnderANewVersion()
    {
        var view = await Update();

        Assert.Equal((true, 48, 3, 2), (view.Enabled, view.IntervalHours, view.RunAtHour, view.Version));
        Assert.Equal((48, 3, 1), (_store.Row.IntervalHours, _store.Row.RunAtHour, _store.Saves));
    }

    [Trait("Type", "B")]
    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(1, 0, true)]
    [InlineData(168, 23, true)]
    [InlineData(169, 23, false)]
    [InlineData(24, 24, false)]
    public async Task ScheduleStaysWithinAWeekAndADay(int intervalHours, int runAtHour, bool accepted)
    {
        if (accepted) Assert.Equal(intervalHours, (await Update(intervalHours, runAtHour)).IntervalHours);
        else await Expect.Failure(() => Update(intervalHours, runAtHour), 400, "INVALID_SCHEDULE");

        Assert.Equal(accepted ? 1 : 0, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ChangeBasedOnAnOldVersionIsRejected()
    {
        await Expect.Failure(() => Update(version: 0), 409, "SCHEDULE_VERSION_CONFLICT");

        Assert.Equal((24, 0), (_store.Row.IntervalHours, _store.Saves));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AssociationAdministratorCannotChangeThePlatformSchedule()
    {
        await Expect.Failure(() => Update(actor: new TestActor()), 403, "FORBIDDEN");

        Assert.Equal(0, _store.Saves);
    }
}
