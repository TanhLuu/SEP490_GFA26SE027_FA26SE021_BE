using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands;

// FN-049-04 Maintain lifecycle and read engagement evidence
public sealed class AdvanceCommunityLifecycleTests
{

    [Fact, UnitCase("FN-049-04", "UTCID06", "N", Pre = "Valid stored state", Input = "AdvanceCommunityLifecycle: closes Due Voting And Continues After One Event Failure",
        Return = "Closes Due Voting And Continues After One Event Failure", Exception = "None")]
    public async Task FN049_04_UTCID06_ClosesDueVotingAndContinuesAfterOneEventFailure()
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
}
