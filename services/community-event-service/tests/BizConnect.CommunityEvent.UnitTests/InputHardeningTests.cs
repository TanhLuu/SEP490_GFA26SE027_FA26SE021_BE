using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Voting;
using Xunit;
namespace BizConnect.CommunityEvent.UnitTests;
public sealed class InputHardeningTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static Event Draft(EventConfiguration config) => Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, Now);
    [Fact]
    public void InvalidPublicationNeverChangesState()
    {
        var old = Draft(new("Old", Now.AddDays(-2), Now.AddDays(-1), VenueName: "Venue"));
        Assert.Equal("EVENT_TIME_INVALID", Assert.Throws<InputValidationException>(() => old.Transition("publish", Now)).Code);
        Assert.Equal(EventStatus.DRAFT, old.Status);
        var missing = Draft(new("Future", Now.AddDays(1), Now.AddDays(2)));
        Assert.Equal("EVENT_LOCATION_REQUIRED", Assert.Throws<InputValidationException>(() => missing.Transition("publish", Now)).Code);
        Assert.Equal(EventStatus.DRAFT, missing.Status);
        var online = Draft(new("Online", Now.AddDays(1), Now.AddDays(2), OnlineUrl: "https://example.com/meeting"));
        online.Transition("publish", Now); Assert.Equal(EventStatus.PUBLISHED, online.Status);
    }
    [Fact]
    public void OversizedTextAndDuplicateChoicesAreRejected()
    {
        Assert.Throws<InputValidationException>(() => Draft(new("Event", Now.AddDays(1), Now.AddDays(2), Description: new string('a', 10001))));
        var error = Assert.Throws<InputValidationException>(() => VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(),
            new("Vote", null, Now, Now.AddDays(1), VotingResultVisibility.INTERNAL_ONLY, "NONE", null, [new(" Yes "), new("YES")]), Now));
        Assert.Equal("VOTING_OPTIONS_DUPLICATE", error.Code); Assert.Equal("options", error.Field);
    }
}
