using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class AssociationNetworkingLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 0, 0, 0, TimeSpan.Zero);
    [Fact]
    public void OnlyRequesterCanWithdrawAndResendingPreservesIdentityAndWaits()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var connection = Connection.Request(a, b, Now);
        Assert.Throws<NetworkingRuleViolation>(() => connection.Transition(b, "CANCELLED", 0, Now));
        connection.Transition(a, "CANCELLED", 0, Now);
        var id = connection.ConnectionId;
        Assert.True(Assert.Throws<NetworkingRuleViolation>(() => connection.RequestAgain(a, Now.AddHours(1), TimeSpan.FromDays(1))).Conflict);
        connection.RequestAgain(b, Now.AddDays(1), TimeSpan.FromDays(1));
        Assert.Equal(id, connection.ConnectionId);
        Assert.Equal(b, connection.RequestedByCompanyId);
        Assert.Equal(ConnectionStatus.PENDING, connection.Status);
        Assert.Equal(2, connection.Version);
        Assert.Throws<NetworkingRuleViolation>(() => connection.Transition(b, "CONNECTED", 2, Now.AddDays(1)));
        connection.Transition(a, "CONNECTED", 2, Now.AddDays(1));
    }
    [Fact]
    public void OnlyBlockerCanUnblockAndPendingInvitationIsClosed()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var connection = Connection.Request(a, b, Now);
        connection.Transition(b, "BLOCKED", 0, Now);
        Assert.Equal(b, connection.BlockedByCompanyId);
        Assert.Throws<NetworkingRuleViolation>(() => connection.RequestAgain(a, Now.AddDays(3), TimeSpan.FromDays(1)));
        Assert.Throws<NetworkingRuleViolation>(() => connection.Unblock(a, 1, Now));
        Assert.Equal(ConnectionStatus.BLOCKED, connection.Status);
        connection.Unblock(b, 1, Now);
        Assert.Equal(ConnectionStatus.CLOSED, connection.Status);
        Assert.Null(connection.BlockedByCompanyId);
    }
    [Fact]
    public void ClosingPostRetainsScopesAndHistoricalFirstPublication()
    {
        var tenant = Guid.NewGuid();
        var post = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), new("Offer", "Supply", "SELL"), [tenant], Now);
        post.Activate(0, Now);
        post.Close(1, Now.AddHours(1));
        Assert.Equal(BusinessNeedStatus.CLOSED, post.Status);
        Assert.Equal(2, post.Version);
        Assert.Equal(Now, post.PublishedAt);
        Assert.Equal(tenant, Assert.Single(post.Scopes).TenantId);
    }
}
