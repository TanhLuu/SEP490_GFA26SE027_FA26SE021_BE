using BizConnect.B2BNetworking.Domain;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;

public sealed class BusinessPostExpiryTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 19, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.NewGuid();
    private static BusinessNeed Post(DateTimeOffset? end = null) => BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), new("Mua hộp giấy", "Quy cách", "BUY"), [Tenant], Now, end);
    [Fact] public void DefaultStartsAtPublicationAndEditingOrResumingDoesNotExtendIt()
    {
        var post = Post(); Assert.Null(post.ExpiresAt);
        post.Activate(0, Now.AddDays(2)); var end = Now.AddDays(32);
        Assert.Equal(end, post.ExpiresAt);
        post.Update(post.Details with { Title = "Sửa nội dung" }, [Tenant], 1, Now.AddDays(3));
        post.Pause(2, Now.AddDays(4)); post.Activate(3, Now.AddDays(5));
        Assert.Equal(end, post.ExpiresAt); Assert.Equal(Now.AddDays(2), post.PublishedAt);
    }
    [Fact] public void CustomDeadlineIsIndependentOfDelivery()
    {
        var post = Post(Now.AddHours(2)); post.Activate(0, Now);
        Assert.Equal(Now.AddHours(2), post.ExpiresAt);
        post.ChangeExpiry(1, Now.AddHours(3), Now.AddHours(1));
        Assert.Equal(Now.AddHours(3), post.ExpiresAt);
        Assert.Throws<BusinessNeedRuleViolation>(() => post.ChangeExpiry(2, Now, Now.AddHours(1)));
        Assert.Throws<BusinessNeedRuleViolation>(() => Post(Now));
    }
    [Fact] public void EndBoundaryClosesDisplayBeforeWorkerAndCannotBeExtendedAfterwards()
    {
        var post = Post(Now.AddHours(1)); post.Activate(0, Now);
        Assert.Equal(BusinessNeedStatus.ACTIVE, BusinessNeedPolicy.EffectiveStatus(post.Status, post.ExpiresAt, Now.AddHours(1).AddTicks(-1)));
        Assert.Equal(BusinessNeedStatus.CLOSED, BusinessNeedPolicy.EffectiveStatus(post.Status, post.ExpiresAt, Now.AddHours(1)));
        Assert.Throws<BusinessNeedRuleViolation>(() => post.ChangeExpiry(1, Now.AddDays(5), Now.AddHours(1)));
        post.CloseAutomatically(Now.AddHours(1)); Assert.Equal(BusinessNeedStatus.CLOSED, post.Status); Assert.Equal(2, post.Version);
        Assert.Throws<BusinessNeedRuleViolation>(() => post.Activate(2, Now.AddHours(1)));
    }
}
