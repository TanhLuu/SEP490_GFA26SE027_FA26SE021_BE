using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands;

// FN-046-01 Create, edit and manage session lifecycle
public sealed class AdvanceCommunityLifecycleTests
{

    [Fact, UnitCase("FN-046-01", "UTCID06", "N", Pre = "One voting session due to close; two events due, the first fails", Input = "Run community lifecycle maintenance",
        Return = "Voting session CLOSED; both events processed despite the failure; 3 items handled", Exception = "None")]
    public async Task FN046_01_UTCID06_ClosesDueVotingAndContinuesAfterOneEventFailure()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        s.ClosesAt = TestData.Now;
        voting.Seed(s);
        store.DueVoting.Add(new(TestData.Tenant, s.VotingSessionId));
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        store.DueEvents.AddRange([new(TestData.Tenant, first), new(TestData.Tenant, second)]);
        store.FailedEvent = first;

        var result = await new AdvanceCommunityLifecycleCommandHandler(store, voting, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance).Handle(new(), default);

        Assert.Equal(3, result);
        Assert.Equal(VotingSessionStatus.CLOSED, voting.Sessions[0].Status);
        Assert.Equal(new[] { first, second }, store.Run);
    }

    [Fact, UnitCase("FN-046-01", "UTCID08", "B", Pre = "Voting session OPEN, closing one tick after now; listed as due", Input = "Run community lifecycle maintenance",
        Return = "Session stays OPEN; 1 item handled", Exception = "None")]
    public async Task FN046_01_UTCID08_SessionNotYetDueStaysOpen()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        s.ClosesAt = TestData.Now.AddTicks(1);
        voting.Seed(s);
        store.DueVoting.Add(new(TestData.Tenant, s.VotingSessionId));

        var result = await new AdvanceCommunityLifecycleCommandHandler(store, voting, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance).Handle(new(), default);

        Assert.Equal(1, result);
        Assert.Equal(VotingSessionStatus.OPEN, voting.Sessions[0].Status);
    }
}
