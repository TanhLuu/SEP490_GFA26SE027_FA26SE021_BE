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
        post.Activate(0, Now.AddDays(2), 7); var end = Now.AddDays(9);
        Assert.Equal(end, post.ExpiresAt);
        post.Update(post.Details with { Title = "Sửa nội dung" }, [Tenant], 1, Now.AddDays(3));
        post.Pause(2, Now.AddDays(4)); post.Activate(3, Now.AddDays(5), 30);
        Assert.Equal(end, post.ExpiresAt); Assert.Equal(Now.AddDays(2), post.PublishedAt);
    }
    [Fact] public void CustomDeadlineIsIndependentOfDeliveryAndPolicy()
    {
        var post = Post(Now.AddHours(2)); post.Activate(0, Now, 30);
        Assert.Equal(Now.AddHours(2), post.ExpiresAt);
        post.ChangeExpiry(1, Now.AddHours(3), Now.AddHours(1), 7);
        Assert.Equal(Now.AddHours(3), post.ExpiresAt);
        Assert.Throws<BusinessNeedRuleViolation>(() => post.ChangeExpiry(2, Now, Now.AddHours(1), 30));
        Assert.Throws<BusinessNeedRuleViolation>(() => Post(Now));
    }
    [Fact] public void EndBoundaryClosesDisplayBeforeWorkerAndCannotBeExtendedAfterwards()
    {
        var post = Post(Now.AddHours(1)); post.Activate(0, Now, 30);
        Assert.Equal("ACTIVE", BusinessNeedPolicy.EffectiveStatus(post.Status, post.ExpiresAt, Now.AddHours(1).AddTicks(-1)));
        Assert.Equal("CLOSED", BusinessNeedPolicy.EffectiveStatus(post.Status, post.ExpiresAt, Now.AddHours(1)));
        Assert.Throws<BusinessNeedRuleViolation>(() => post.ChangeExpiry(1, Now.AddDays(5), Now.AddHours(1), 30));
        post.CloseAutomatically(Now.AddHours(1)); Assert.Equal("CLOSED", post.Status); Assert.Equal(2, post.Version);
        Assert.Throws<BusinessNeedRuleViolation>(() => post.Activate(2, Now.AddHours(1), 30));
    }
    [Fact] public void PolicyIsVersionedAndRejectsInvalidDurations()
    {
        var policy = BusinessPostPolicy.Initialize(30); policy.Update(7, 0, Guid.NewGuid(), Now);
        Assert.Equal(7, policy.DefaultLifetimeDays); Assert.Equal(1, policy.Version);
        Assert.Throws<BusinessNeedRuleViolation>(() => policy.Update(5, 0, Guid.NewGuid(), Now));
        Assert.Throws<BusinessNeedRuleViolation>(() => BusinessPostPolicy.Initialize(0));
        Assert.Throws<BusinessNeedRuleViolation>(() => BusinessPostPolicy.Initialize(366));
    }
}
