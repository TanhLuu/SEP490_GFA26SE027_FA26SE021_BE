using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Voting;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class VotingAndEventLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 16, 5, 0, 0, TimeSpan.Zero);
    private static VotingSession Session(decimal? minimum = 50m) => VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(),
        new("Vote", null, Now.AddMinutes(-1), Now.AddHours(1), VotingResultVisibility.PUBLISHED_AFTER_CLOSE, "SIMPLE_MAJORITY", null,
            [new("Yes"), new("No")], minimum), Now);


    [Fact]
    public void EmptySnapshotAndZeroVotesAreNeverRecognized_AndOpenedConfigurationIsFrozen()
    {
        var session = Session(); session.Open([], Now);
        Assert.Throws<VotingStateException>(() => session.Update(new("Other", null, Now, Now.AddDays(1), VotingResultVisibility.INTERNAL_ONLY, "NONE", null, [])));
        session.Close(Now);
        var result = VotingResultCalculator.Calculate(session, 0, new Dictionary<Guid, long>());
        Assert.False(result.QuorumReached); Assert.False(result.Recognized);
        Assert.Throws<VotingStateException>(() => session.ValidateCast(session.Options.First().VotingOptionId, Now));
    }



    [Fact]
    public void RegistrationDeadlineIsExclusive_AndClosingDoesNotCompleteEvent()
    {
        var e = Event.Create(Guid.NewGuid(), Guid.NewGuid(), new("Event", Now.AddHours(1), Now.AddHours(2),
            RegistrationClosesAt: Now.AddMinutes(5), VenueName: "Test venue"), Now);
        e.Transition("publish", Now); e.Transition("open", Now);
        Assert.Throws<EventStateException>(() => EventRegistration.Create(e, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, Now.AddMinutes(5)));
        e.Transition("close", Now.AddMinutes(5)); Assert.Equal(EventStatus.CLOSED, e.Status);
        Assert.Throws<EventStateException>(() => e.Transition("complete", Now.AddMinutes(6)));
        e.Transition("complete", Now.AddHours(2)); Assert.Equal(EventStatus.COMPLETED, e.Status);
    }
}
