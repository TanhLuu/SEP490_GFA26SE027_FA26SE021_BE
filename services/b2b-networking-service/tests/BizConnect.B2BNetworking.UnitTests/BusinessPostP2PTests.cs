using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;
public sealed class BusinessPostP2PTests
{
    private sealed record Actor(Guid? AccountId, Guid? CompanyId, string? Role, string? ScopeType, Guid? TenantId,
        IReadOnlySet<string> Permissions) : ICurrentActor;
    [Theory]
    [InlineData("BUY")]
    [InlineData("SELL")]
    public void BusinessPostsAndPeerConnectionRequireOwnerThenRecipientConsent(string direction)
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var tenant = Guid.NewGuid(); var account = Guid.NewGuid();
        var actor = new Actor(account, a, "BUSINESS_OWNER", "COMPANY", null, new HashSet<string>());
        Assert.Equal(account, BusinessNeedAuthorization.RequireCompanyOwner(actor, a));
        Assert.Throws<RequestFailure>(() => BusinessNeedAuthorization.RequireCompanyOwner(actor, b));
        var post = BusinessNeed.Create(a, account, new("Offer", "Public business description", direction), [tenant], DateTimeOffset.UtcNow);
        Assert.Equal(BusinessNeedStatus.DRAFT, post.Status); post.Activate(0, DateTimeOffset.UtcNow); Assert.Equal(BusinessNeedStatus.ACTIVE, post.Status);
        var connection = Connection.Request(b, a, DateTimeOffset.UtcNow);
        Assert.Equal(ConnectionStatus.PENDING, connection.Status);
        Assert.Equal("CONNECTION_RECIPIENT_REQUIRED", Assert.Throws<NetworkingRuleViolation>(() => connection.Transition(b, "CONNECTED", 0, DateTimeOffset.UtcNow)).Message);
        connection.Transition(a, ConnectionStatus.CONNECTED, 0, DateTimeOffset.UtcNow); Assert.Equal(ConnectionStatus.CONNECTED, connection.Status);
        Assert.Throws<NetworkingRuleViolation>(() => connection.Transition(Guid.NewGuid(), "CLOSED", 1, DateTimeOffset.UtcNow));
    }
    [Theory]
    [InlineData("ASSOCIATION_ADMIN")]
    [InlineData("CUSTOM")]
    [InlineData("SUPER_ADMIN")]
    public void AdministratorsCannotActAsTheCompanyOwnerEvenWithFormerPermissions(string role)
    {
        var company = Guid.NewGuid();
        var actor = new Actor(Guid.NewGuid(), company, role, "TENANT", Guid.NewGuid(), new HashSet<string> { "B2B_OPPORTUNITY_MANAGE", "B2B_INTRODUCTION_MANAGE" });
        Assert.Equal(403, Assert.Throws<RequestFailure>(() => BusinessNeedAuthorization.RequireCompanyOwner(actor, company)).Status);
        Assert.Throws<NetworkingRuleViolation>(() => BusinessIntroduction.Send("ASSOCIATION", Guid.NewGuid(), company, Guid.NewGuid(), null, null, DateTimeOffset.UtcNow));
    }
    [Fact]
    public void RetiredSourcesAndClassificationsAreRejected()
    {
        Assert.Throws<NetworkingRuleViolation>(() => NetworkingPolicy.Context(Guid.NewGuid(), "TRADE_OPPORTUNITY", Guid.NewGuid()));
        foreach (var direction in new[] { "FIND_PARTNER", "FIND_SUPPLIER", "SERVICE", "OTHER" })
            Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(new("Title", "Description", direction), []));
    }
}
