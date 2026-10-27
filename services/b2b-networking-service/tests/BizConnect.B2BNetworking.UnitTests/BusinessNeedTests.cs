using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class BusinessNeedTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.NewGuid();
    private static BusinessNeedDetails Details() => new("  Need title  ", "Description", "BUY");
    private static BusinessNeed Need() => BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), Details(), [Tenant], Now);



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

}
