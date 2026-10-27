using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class BusinessNeedTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.NewGuid();
    private static BusinessNeedDetails Details() => new("  Need title  ", "Description", "BUY");
    private static BusinessNeed Need() => BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), Details(), [Tenant], Now);

    [Theory]
    [InlineData("BUY")]
    [InlineData("SELL")]
    public void DraftRequiresExplicitAssociationAndNormalizesScopes(string direction)
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), Details() with { NeedType = direction }, [Tenant, Tenant], Now);
        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);
        Assert.Equal("Need title", need.Title);
        Assert.Single(need.Scopes);
        Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(Details(), []));
        Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(Details(), [Guid.Empty]));
        Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(Details() with { NeedType = "FIND_PARTNER" }, [Tenant]));
    }

    [Theory]
    [InlineData("ACTIVE", true, true, true, true, true)]
    [InlineData("DRAFT", true, true, true, true, false)]
    [InlineData("PAUSED", true, true, true, true, false)]
    [InlineData("ACTIVE", false, true, true, true, false)]
    [InlineData("ACTIVE", true, false, true, true, false)]
    [InlineData("ACTIVE", true, true, false, true, false)]
    [InlineData("ACTIVE", true, true, true, false, false)]
    public void DiscoveryRequiresExactSharedAssociation(string status, bool active, bool matchingScope, bool callerMember, bool ownerMember, bool expected)
    {
        Assert.Equal(expected, BusinessNeedPolicy.CanDiscover(Enum.Parse<BusinessNeedStatus>(status), active, matchingScope, callerMember, ownerMember));
    }

    [Fact]
    public void LifecyclePreservesFirstPublicationAndChecksVersion()
    {
        var need = Need();
        Assert.Throws<BusinessNeedRuleViolation>(() => need.Pause(0, Now));
        need.Activate(0, Now);
        need.Pause(1, Now.AddMinutes(1));
        need.Activate(2, Now.AddMinutes(2));
        need.Update(Details() with { Title = "Latest" }, [Tenant], 3, Now.AddMinutes(3));
        Assert.True(Assert.Throws<BusinessNeedRuleViolation>(() => need.Update(Details(), [Tenant], 3, Now)).Conflict);
        Assert.Equal("Latest", need.Title);
        Assert.Equal(Now, need.PublishedAt);
        need.Close(4, Now.AddMinutes(4));
        Assert.Throws<BusinessNeedRuleViolation>(() => need.Activate(5, Now));
        Assert.Throws<BusinessNeedRuleViolation>(() => need.Update(Details(), [Tenant], 5, Now));
    }

    [Fact]
    public void DeliveryWindowDoesNotScheduleOrExpireThePost()
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), Details() with {
            Trade = new(RequiredFrom: Now.AddDays(-2), RequiredUntil: Now.AddDays(-1))
        }, [Tenant], Now.AddDays(-3));
        need.Activate(0, Now.AddDays(-3));
        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
        Assert.True(BusinessNeedPolicy.CanDiscover(need.Status, true, true, true, true));
        need.Pause(1, Now);
        Assert.False(BusinessNeedPolicy.CanDiscover(need.Status, true, true, true, true));
    }
}
