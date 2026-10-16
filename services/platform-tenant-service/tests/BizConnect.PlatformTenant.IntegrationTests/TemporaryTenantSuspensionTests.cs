using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;
namespace BizConnect.PlatformTenant.IntegrationTests;
// Pure aggregate transitions: no host, database or container.
public sealed class TemporaryTenantSuspensionTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static Tenant Active()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "TEST", "Hiệp hội", Guid.NewGuid(), Now);
        tenant.StartProvisioning(Now); tenant.Activate(Now); return tenant;
    }
    [Fact]
    public void Suspension_and_restore_preserve_activation_and_record_each_reason()
    {
        var tenant = Active(); var actor = Guid.NewGuid(); var initialVersion = tenant.Version;
        tenant.Suspend(actor, "  Tạm kiểm tra  ", Now.AddDays(1));
        Assert.Equal(TenantStatus.SUSPENDED, tenant.Status);
        Assert.Null(tenant.ClosedAt); Assert.Equal(Now, tenant.ActivatedAt);
        Assert.Equal("Tạm kiểm tra", tenant.StatusHistory.Last().Reason);
        Assert.Equal(actor, tenant.StatusHistory.Last().ChangedByAccountId);
        tenant.Restore(actor, "Đã xử lý", Now.AddDays(2));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status); Assert.Equal(initialVersion + 2, tenant.Version);
        Assert.Equal("Đã xử lý", tenant.StatusHistory.Last().Reason);
        Assert.Equal(Now, tenant.ActivatedAt); Assert.Null(tenant.ClosedAt);
    }
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Hai\nbước")]
    public void Suspension_requires_a_valid_reason(string reason)
    {
        var tenant = Active();
        Assert.Throws<DomainValidationException>(() => tenant.Suspend(Guid.NewGuid(), reason, Now));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
    }
    [Fact]
    public void Invalid_transitions_and_empty_actor_do_not_change_state()
    {
        var tenant = Active();
        Assert.Throws<DomainValidationException>(() => tenant.Restore(Guid.NewGuid(), "Lý do", Now));
        Assert.Throws<DomainValidationException>(() => tenant.Suspend(Guid.Empty, "Lý do", Now));
        tenant.Suspend(Guid.NewGuid(), "Lý do", Now);
        Assert.Throws<DomainValidationException>(() => tenant.Suspend(Guid.NewGuid(), "Lặp", Now));
        var pending = Tenant.CreatePending(Guid.NewGuid(), "PENDING", "Chờ", Guid.NewGuid(), Now);
        Assert.Throws<DomainValidationException>(() => pending.Suspend(Guid.NewGuid(), "Lý do", Now));
    }
}
