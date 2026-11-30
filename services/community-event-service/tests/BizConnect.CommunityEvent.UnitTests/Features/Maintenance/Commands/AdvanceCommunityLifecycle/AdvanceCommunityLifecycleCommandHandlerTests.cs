using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands.AdvanceCommunityLifecycle;

public sealed class AdvanceCommunityLifecycleCommandHandlerTests
{


    [Fact]
    public async Task ClosesDueVotingAndContinuesAfterOneEventFailure()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var outbox = new TestUnit();
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        s.ClosesAt = TestData.Now;
        voting.Seed(s);
        store.DueVoting.Add(new(TestData.Tenant, s.VotingSessionId));
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        store.DueEvents.AddRange([new(TestData.Tenant, first), new(TestData.Tenant, second)]);
        store.FailedEvent = first;

        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance);
        var result = await handler.Handle(new(), default);

        Assert.Equal(3, result);
        Assert.Equal(VotingSessionStatus.CLOSED, voting.Sessions[0].Status);
        Assert.Equal(new[] { first, second }, store.Run);
        Assert.Equal(TestData.Now, voting.Sessions[0].PublishedAt);
        await handler.Handle(new(), default);
        Assert.Contains("VOTING_RESULTS_PUBLISHED", Assert.Single(outbox.Messages).Payload);
    }

    [Fact]
    public async Task SessionNotYetDueStaysOpen()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        s.ClosesAt = TestData.Now.AddTicks(1);
        voting.Seed(s);
        store.DueVoting.Add(new(TestData.Tenant, s.VotingSessionId));

        var outbox = new TestUnit();
        var result = await new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance).Handle(new(), default);

        Assert.Equal(1, result);
        Assert.Equal(VotingSessionStatus.OPEN, voting.Sessions[0].Status);
        Assert.Empty(outbox.Messages);
    }
}
