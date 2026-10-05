using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class TenantOverrideTests
{
    private static readonly DateTimeOffset Start =
        new(2027, 10, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FeatureOverride_ValidPeriodAndBoundaryTouchBehaveCorrectly()
    {
        var item = TenantFeatureOverride.Create(
            Guid.NewGuid(), Guid.NewGuid(), true, "Trial", Start, Start.AddDays(10),
            Guid.NewGuid(), Start);

        Assert.True(item.IsEffectiveAt(Start));
        Assert.False(item.IsEffectiveAt(Start.AddDays(10)));
        Assert.False(item.Overlaps(Start.AddDays(10), Start.AddDays(20)));
        Assert.True(item.Overlaps(Start.AddDays(9), Start.AddDays(20)));
    }

    [Fact]
    public void FeatureOverride_InvalidPeriod_Throws()
    {
        Assert.Throws<DomainValidationException>(() => TenantFeatureOverride.Create(
            Guid.NewGuid(), Guid.NewGuid(), true, "Invalid", Start, Start,
            Guid.NewGuid(), Start));
    }

    [Fact]
    public void QuotaOverride_NegativeLimit_Throws()
    {
        Assert.Throws<DomainValidationException>(() => TenantQuotaOverride.Create(
            Guid.NewGuid(), Guid.NewGuid(), -1m, "Invalid", Start, null,
            Guid.NewGuid(), Start));
    }

    [Fact]
    public void QuotaOverride_BoundaryTouchDoesNotOverlap()
    {
        var item = TenantQuotaOverride.Create(
            Guid.NewGuid(), Guid.NewGuid(), 100m, "Temporary", Start,
            Start.AddDays(10), Guid.NewGuid(), Start);

        Assert.False(item.Overlaps(Start.AddDays(10), null));
    }
}
