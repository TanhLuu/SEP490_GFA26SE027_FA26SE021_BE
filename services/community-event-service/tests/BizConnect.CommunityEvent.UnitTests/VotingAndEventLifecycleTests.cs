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
    public void QuorumRoundsUp_AndMajorityCannotOverrideMissingTurnout()
    {
        var session = Session();
        session.Open(Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()), Now);
        session.Close(Now.AddMinutes(1));
        var option = session.Options.First().VotingOptionId;
        var insufficient = VotingResultCalculator.Calculate(session, 3, new Dictionary<Guid, long> { [option] = 1 });
        Assert.Equal(2, insufficient.RequiredVotes);
        Assert.False(insufficient.QuorumReached);
        Assert.False(insufficient.Recognized);
        Assert.Null(insufficient.Decision);
        var sufficient = VotingResultCalculator.Calculate(session, 3, new Dictionary<Guid, long> { [option] = 2 });
        Assert.True(sufficient.QuorumReached);
        Assert.True(sufficient.Recognized);
        Assert.Equal(option, Assert.Single(sufficient.Decision!.QualifyingOptionIds));
    }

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
    public void OldSessionWithoutQuorumKeepsOriginalRule()
    {
        var session = Session(null); session.Open([Guid.NewGuid()], Now); session.Close(Now);
        var result = VotingResultCalculator.Calculate(session, 100, new Dictionary<Guid, long> { [session.Options.First().VotingOptionId] = 1 });
        Assert.Null(result.MinimumTurnoutPercent); Assert.True(result.Recognized);
    }

    [Fact]
    public void PaymentHoldUsesEarliestDeadline_AndWaitlistPromotionGetsItsOwnHold()
    {
        var e = Event.Create(Guid.NewGuid(), Guid.NewGuid(), new("Event", Now.AddHours(2), Now.AddHours(3),
            PaymentRequired: true, Capacity: 1, RegistrationClosesAt: Now.AddMinutes(10), VenueName: "Test venue"), Now);
        e.Transition("publish", Now); e.Transition("open", Now);
        var r = EventRegistration.Create(e, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, Now);
        Assert.Equal(Now.AddMinutes(10), r.HoldExpiresAt); Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        var waiting = EventRegistration.Create(e, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, Now);
        Assert.Equal(EventRegistrationStatus.WAITLISTED, waiting.Status); Assert.Null(waiting.HoldExpiresAt);
        Assert.Throws<EventStateException>(() => waiting.Promote(e, 1, Now));
        r.CancelFailedPayment(Now.AddMinutes(2));
        waiting.Promote(e, 0, Now.AddMinutes(2));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, waiting.Status); Assert.Equal(Now.AddMinutes(10), waiting.HoldExpiresAt);
        var replacement = EventRegistration.Create(e, r.AccountId, r.CompanyId, r.MembershipId, 1, Now.AddMinutes(3));
        Assert.NotEqual(r.RegistrationId, replacement.RegistrationId); Assert.Equal(EventRegistrationStatus.CANCELLED, r.Status);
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
