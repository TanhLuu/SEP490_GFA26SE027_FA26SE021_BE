using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class PlatformPlanTests
{
    [Fact]
    public void Create_WithValidValues_TrimsCodeAndCreatesPlan()
    {
        var createdAt = DateTimeOffset.UtcNow;

        var plan = PlatformPlan.Create(
            "  PRO  ",
            "  Professional  ",
            " Description ",
            CatalogStatus.ACTIVE,
            createdAt);

        Assert.NotEqual(Guid.Empty, plan.PlanId);
        Assert.Equal("PRO", plan.Code);
        Assert.Equal("Professional", plan.Name);
        Assert.Equal("Description", plan.Description);
        Assert.Equal(CatalogStatus.ACTIVE, plan.Status);
        Assert.Equal(createdAt, plan.CreatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyCode_Throws(string? code)
    {
        Assert.Throws<DomainValidationException>(() => PlatformPlan.Create(
            code,
            "Plan",
            null,
            CatalogStatus.ACTIVE,
            DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyName_Throws(string? name)
    {
        Assert.Throws<DomainValidationException>(() => PlatformPlan.Create(
            "PLAN",
            name,
            null,
            CatalogStatus.ACTIVE,
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithUndefinedStatus_Throws()
    {
        Assert.Throws<DomainValidationException>(() => PlatformPlan.Create(
            "PLAN",
            "Plan",
            null,
            (CatalogStatus)999,
            DateTimeOffset.UtcNow));
    }
}
