using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

public sealed class EngagementRefreshGateTests
{
    [Fact]
    public void OneAssociationRunsOneRefreshAtATime()
    {
        var gate = new EngagementRefreshGate();
        var tenant = Guid.NewGuid();

        Assert.True(gate.TryStart(tenant));
        Assert.False(gate.TryStart(tenant));
        gate.Finish(tenant);
        Assert.True(gate.TryStart(tenant));
    }

    [Fact]
    public void TheServiceRunsAtMostItsConcurrentLimit()
    {
        var gate = new EngagementRefreshGate(maxConcurrent: 2);
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();

        Assert.True(gate.TryStart(a));
        Assert.True(gate.TryStart(b));
        Assert.False(gate.TryStart(c));
        gate.Finish(a);
        Assert.True(gate.TryStart(c));
    }

    [Fact]
    public void ARefusedStartDoesNotHoldTheAssociation()
    {
        var gate = new EngagementRefreshGate(maxConcurrent: 1);
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        Assert.True(gate.TryStart(a));

        Assert.False(gate.TryStart(b));
        gate.Finish(a);

        Assert.True(gate.TryStart(b));
    }
}
