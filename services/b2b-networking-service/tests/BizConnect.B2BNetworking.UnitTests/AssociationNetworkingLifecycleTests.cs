using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class AssociationNetworkingLifecycleTests
{
    [Fact]
    public Task UnchangedMatchingInputsDoNotRefreshForever() => MatchingPolicies.AssertMaintenanceAsync();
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
        Assert.Equal("PENDING", connection.Status);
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
        Assert.Equal("BLOCKED", connection.Status);
        connection.Unblock(b, 1, Now);
        Assert.Equal("CLOSED", connection.Status);
        Assert.Null(connection.BlockedByCompanyId);
    }
    [Fact]
    public void ReconnectedConversationPreservesHistoryButCannotOpenWhilePending()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var connection = Connection.Request(a, b, Now);
        connection.Transition(b, "CONNECTED", 0, Now);
        var conversation = Conversation.Open(connection, a, Now); var id = conversation.ConversationId;
        connection.Transition(a, "CLOSED", 1, Now); conversation.Close();
        connection.RequestAgain(a, Now.AddDays(1), TimeSpan.FromDays(1));
        Assert.Throws<MessagingRuleViolation>(() => conversation.Reopen(connection));
        connection.Transition(b, "CONNECTED", connection.Version, Now.AddDays(1));
        conversation.Reopen(connection);
        Assert.Equal(id, conversation.ConversationId);
        Assert.Equal("ACTIVE", conversation.Status);
        Assert.Equal(Now, connection.ConnectedAt);
    }
    [Fact]
    public void UnblockEndsConnectedChatAndChecksVersion()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var connection = Connection.Request(a, b, Now);
        connection.Transition(b, "CONNECTED", 0, Now);
        var chat = Conversation.Open(connection, a, Now); var id = chat.ConversationId;
        connection.Transition(a, "BLOCKED", 1, Now); chat.Close();
        Assert.Throws<NetworkingRuleViolation>(() => connection.Unblock(b, 2, Now));
        Assert.Throws<NetworkingRuleViolation>(() => connection.Unblock(a, 1, Now));
        connection.Unblock(a, 2, Now);
        Assert.Throws<MessagingRuleViolation>(() => chat.Reopen(connection));
        Assert.Equal("CLOSED", connection.Status); Assert.Equal("CLOSED", chat.Status);
        Assert.Equal(id, chat.ConversationId); Assert.Equal(3, connection.Version);
        Assert.Equal(Now, connection.ClosedAt); Assert.Null(connection.BlockedByCompanyId);
    }
    [Fact]
    public void BuyNeedsPreferActiveSellerPostsInsteadOfOtherBuyers()
    {
        var seller = new MatchingCompany(Guid.NewGuid(), "Seller", "Inventory", 1, [], [new(Guid.NewGuid(), "SELL", "Inventory", "ERP")]);
        var buyer = seller with { CompanyId = Guid.NewGuid(), Posts = [new(Guid.NewGuid(), "BUY", "Inventory", "ERP")] };
        Assert.Equal(seller.CompanyId, Assert.Single(MatchingPolicy.PreferredCandidates("BUY", [buyer, seller])));
        Assert.Equal(buyer.CompanyId, Assert.Single(MatchingPolicy.PreferredCandidates("SELL", [buyer, seller])));
        Assert.Equal(2, MatchingPolicy.PreferredCandidates("BUY", [seller with { Posts = [] }, buyer]).Count);
    }
    [Fact]
    public void ExpiredProposalDoesNotPretendTheMeetingHappened()
    {
        var meeting = Meeting.Create(Guid.NewGuid(), Guid.NewGuid(), "Meeting", null, "OFFLINE", "Office", null, Now.AddHours(1), Now.AddHours(2), Now);
        Assert.Throws<MeetingRuleViolation>(() => meeting.ExpireProposal(Now));
        meeting.ExpireProposal(Now.AddHours(1));
        Assert.Equal("CANCELLED", meeting.Status);
        Assert.Throws<MeetingRuleViolation>(() => meeting.Complete(meeting.Version, Now.AddHours(3)));
    }
    [Fact]
    public void ExpiringPostRetainsScopesAndHistoricalFirstPublication()
    {
        var tenant = Guid.NewGuid();
        var post = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), new("Offer", "Supply", "SELL", ValidUntil: Now.AddHours(1)), [tenant], Now);
        post.Activate(0, Now);
        Assert.Throws<BusinessNeedRuleViolation>(() => post.Expire(Now));
        Assert.Equal(1, post.Version);
        post.Expire(Now.AddHours(1));
        Assert.Equal("EXPIRED", post.Status);
        Assert.Equal(2, post.Version);
        Assert.Equal(Now, post.PublishedAt);
        Assert.Equal(tenant, Assert.Single(post.Scopes).TenantId);
    }
}
