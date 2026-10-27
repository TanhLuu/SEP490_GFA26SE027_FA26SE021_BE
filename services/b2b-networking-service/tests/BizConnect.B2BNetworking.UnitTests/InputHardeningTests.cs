using BizConnect.B2BNetworking.Domain;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;
public sealed class InputHardeningTests
{
    [Fact]
    public void OldDeliveryDraftCannotBecomeDiscoverable()
    {
        var now = DateTimeOffset.UtcNow;
        var post = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new("Buy paper", "Required paper supply", "BUY", new(RequiredUntil: now.AddDays(-1))), [Guid.NewGuid()], now);
        var error = Assert.Throws<BusinessNeedRuleViolation>(() => post.Activate(post.Version, now));
        Assert.Equal("NEED_DELIVERY_WINDOW_ELAPSED", error.Message); Assert.Equal(BusinessNeedStatus.DRAFT, post.Status);
    }
}
