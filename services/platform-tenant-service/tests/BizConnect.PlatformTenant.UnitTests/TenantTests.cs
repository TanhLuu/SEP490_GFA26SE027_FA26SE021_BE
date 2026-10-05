using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Domain.Services;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class TenantTests
{
    private static readonly DateTimeOffset Now =
        new(2027, 1, 31, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreatePending_WithValidData_CreatesPendingTenantAndHistory()
    {
        var adminId = Guid.NewGuid();
        var tenant = Tenant.CreatePending(
            Guid.NewGuid(),
            "VINASA-A1B2C3D4",
            "Vietnam Software Association",
            "Asia/Ho_Chi_Minh",
            "vi-VN",
            adminId,
            Now);

        Assert.Equal(TenantStatus.PENDING, tenant.Status);
        Assert.Null(tenant.ProvisionedAt);
        Assert.Null(tenant.ActivatedAt);
        Assert.Equal(1, tenant.Version);
        var history = Assert.Single(tenant.StatusHistory);
        Assert.Null(history.FromStatus);
        Assert.Equal(TenantStatus.PENDING, history.ToStatus);
        Assert.Equal(adminId, history.ChangedByAccountId);
    }

    [Theory]
    [InlineData(null, "Legal Name", "Asia/Ho_Chi_Minh", "vi-VN")]
    [InlineData("", "Legal Name", "Asia/Ho_Chi_Minh", "vi-VN")]
    [InlineData("CODE", null, "Asia/Ho_Chi_Minh", "vi-VN")]
    [InlineData("CODE", "Legal Name", "", "vi-VN")]
    [InlineData("CODE", "Legal Name", "Asia/Ho_Chi_Minh", "")]
    public void CreatePending_WithInvalidRequiredValue_Throws(
        string? code,
        string? legalName,
        string? timezone,
        string? locale)
    {
        Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(
            Guid.NewGuid(),
            code,
            legalName,
            timezone,
            locale,
            Guid.NewGuid(),
            Now));
    }

    [Fact]
    public void TenantCodeGenerator_NormalizesAndLimitsCode()
    {
        var code = TenantCodeGenerator.Generate(
            " Hiệp hội Phần mềm Việt Nam ",
            "Unused",
            Guid.Parse("a1b2c3d4-0000-0000-0000-000000000000"));

        Assert.Equal("HIEP-HOI-PHAN-MEM-VIET-NAM-A1B2C3D4", code);
        Assert.True(code.Length <= 50);
    }

    [Fact]
    public void StartProvisioning_FromPending_TransitionsAndAppendsHistory()
    {
        var tenant = CreatePending();

        Assert.True(tenant.StartProvisioning(Now.AddDays(1)));

        Assert.Equal(TenantStatus.PROVISIONING, tenant.Status);
        var history = tenant.StatusHistory.Last();
        Assert.Equal(TenantStatus.PENDING, history.FromStatus);
        Assert.Equal(TenantStatus.PROVISIONING, history.ToStatus);
        Assert.Null(history.ChangedByAccountId);
    }

    [Fact]
    public void Activate_FromPending_Throws()
    {
        var tenant = CreatePending();

        Assert.Throws<DomainValidationException>(() => tenant.Activate(Now.AddDays(1)));
    }

    [Fact]
    public void Activate_FromProvisioning_TransitionsAndSetsTimestamps()
    {
        var tenant = CreatePending();
        tenant.StartProvisioning(Now.AddDays(1));
        var activatedAt = Now.AddDays(2);

        Assert.True(tenant.Activate(activatedAt));

        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
        Assert.Equal(activatedAt, tenant.ProvisionedAt);
        Assert.Equal(activatedAt, tenant.ActivatedAt);
        Assert.Equal(TenantStatus.ACTIVE, tenant.StatusHistory.Last().ToStatus);
        Assert.False(tenant.Activate(activatedAt.AddDays(1)));
        Assert.Equal(activatedAt, tenant.ActivatedAt);
    }

    [Fact]
    public void StartProvisioning_FromActive_Throws()
    {
        var tenant = CreatePending();
        tenant.StartProvisioning(Now.AddDays(1));
        tenant.Activate(Now.AddDays(2));

        Assert.Throws<DomainValidationException>(
            () => tenant.StartProvisioning(Now.AddDays(3)));
    }

    [Fact]
    public void Lifecycle_ActiveSuspendReactivateClosingClosed_PreservesHistory()
    {
        var tenant = CreateActive();
        var actorId = Guid.NewGuid();

        Assert.True(tenant.Suspend("Compliance review", actorId, Now.AddDays(3)));
        Assert.False(tenant.Suspend("Retry", actorId, Now.AddDays(3)));
        Assert.True(tenant.Reactivate("Review completed", actorId, Now.AddDays(4)));
        Assert.True(tenant.StartClosing("Customer requested", actorId, Now.AddDays(5)));
        Assert.True(tenant.Close("Decommission completed", actorId, Now.AddDays(6)));

        Assert.Equal(TenantStatus.CLOSED, tenant.Status);
        Assert.Equal(Now.AddDays(6), tenant.ClosedAt);
        Assert.Equal(
            new[]
            {
                TenantStatus.PENDING,
                TenantStatus.PROVISIONING,
                TenantStatus.ACTIVE,
                TenantStatus.SUSPENDED,
                TenantStatus.ACTIVE,
                TenantStatus.CLOSING,
                TenantStatus.CLOSED
            },
            tenant.StatusHistory.Select(item => item.ToStatus));
    }

    [Fact]
    public void StartClosing_FromPending_Throws()
    {
        var tenant = CreatePending();

        Assert.Throws<DomainValidationException>(() => tenant.StartClosing(
            "Invalid",
            Guid.NewGuid(),
            Now.AddDays(1)));
    }

    private static Tenant CreatePending() => Tenant.CreatePending(
        Guid.NewGuid(),
        "TENANT-A1B2C3D4",
        "Tenant",
        "Asia/Ho_Chi_Minh",
        "vi-VN",
        Guid.NewGuid(),
        Now);

    private static Tenant CreateActive()
    {
        var tenant = CreatePending();
        tenant.StartProvisioning(Now.AddDays(1));
        tenant.Activate(Now.AddDays(2));
        return tenant;
    }
}
