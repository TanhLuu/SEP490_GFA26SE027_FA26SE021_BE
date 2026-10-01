using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class PlanVersionTests
{
    private static readonly DateTimeOffset EffectiveFrom = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithValidFeatureAndQuotaMappings_CreatesImmutableSnapshot()
    {
        var featureId = Guid.NewGuid();
        var quotaId = Guid.NewGuid();

        var version = CreateVersion(
            features: [(featureId, true)],
            quotas: [(quotaId, 100m)]);

        Assert.NotEqual(Guid.Empty, version.PlanVersionId);
        Assert.Equal("VND", version.Currency);
        Assert.Single(version.Features);
        Assert.Equal(featureId, version.Features.Single().FeatureId);
        Assert.True(version.Features.Single().IsEnabled);
        Assert.Single(version.Quotas);
        Assert.Equal(100m, version.Quotas.Single().LimitValue);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveVersionNumber_Throws(int versionNo)
    {
        Assert.Throws<DomainValidationException>(() => CreateVersion(versionNo: versionNo));
    }

    [Fact]
    public void Create_WithNegativePrice_Throws()
    {
        Assert.Throws<DomainValidationException>(() => CreateVersion(priceAmount: -0.01m));
    }

    [Theory]
    [InlineData("")]
    [InlineData("VN")]
    [InlineData("VNDD")]
    public void Create_WithInvalidCurrency_Throws(string currency)
    {
        Assert.Throws<DomainValidationException>(() => CreateVersion(currency: currency));
    }

    [Fact]
    public void Create_WithEffectiveToEqualToEffectiveFrom_Throws()
    {
        Assert.Throws<DomainValidationException>(() => CreateVersion(effectiveTo: EffectiveFrom));
    }

    [Fact]
    public void Create_WithEffectiveToBeforeEffectiveFrom_Throws()
    {
        Assert.Throws<DomainValidationException>(() => CreateVersion(
            effectiveTo: EffectiveFrom.AddDays(-1)));
    }

    [Fact]
    public void Create_WithoutEffectiveFrom_Throws()
    {
        Assert.Throws<DomainValidationException>(() => PlanVersion.Create(
            Guid.NewGuid(),
            1,
            0,
            "USD",
            BillingPeriod.MONTHLY,
            default,
            null,
            DateTimeOffset.UtcNow,
            [],
            []));
    }

    [Fact]
    public void Create_WithDuplicateFeature_Throws()
    {
        var featureId = Guid.NewGuid();

        Assert.Throws<DomainValidationException>(() => CreateVersion(
            features: [(featureId, true), (featureId, false)]));
    }

    [Fact]
    public void Create_WithDuplicateQuota_Throws()
    {
        var quotaId = Guid.NewGuid();

        Assert.Throws<DomainValidationException>(() => CreateVersion(
            quotas: [(quotaId, 1m), (quotaId, 2m)]));
    }

    [Fact]
    public void Create_WithNegativeQuota_Throws()
    {
        Assert.Throws<DomainValidationException>(() => CreateVersion(
            quotas: [(Guid.NewGuid(), -1m)]));
    }

    [Fact]
    public void Overlaps_DetectsOverlapAndAllowsTouchingBoundaries()
    {
        var version = CreateVersion(effectiveTo: EffectiveFrom.AddMonths(1));

        Assert.True(version.Overlaps(
            EffectiveFrom.AddDays(1),
            EffectiveFrom.AddMonths(2)));
        Assert.False(version.Overlaps(
            EffectiveFrom.AddMonths(1),
            EffectiveFrom.AddMonths(2)));
    }

    [Fact]
    public void CloseAt_WhenOpen_ClosesAtRequestedInstantOnly()
    {
        var featureId = Guid.NewGuid();
        var quotaId = Guid.NewGuid();
        var version = CreateVersion(
            features: [(featureId, true)],
            quotas: [(quotaId, 100m)]);
        var effectiveTo = EffectiveFrom.AddMonths(1);

        version.CloseAt(effectiveTo);

        Assert.Equal(effectiveTo, version.EffectiveTo);
        Assert.Equal(1, version.VersionNo);
        Assert.Equal(500000m, version.PriceAmount);
        Assert.Equal("VND", version.Currency);
        Assert.Equal(BillingPeriod.MONTHLY, version.BillingPeriod);
        Assert.Equal(EffectiveFrom, version.EffectiveFrom);
        Assert.Equal(featureId, Assert.Single(version.Features).FeatureId);
        Assert.Equal(quotaId, Assert.Single(version.Quotas).QuotaId);
    }

    [Fact]
    public void CloseAt_WhenAlreadyClosed_Throws()
    {
        var version = CreateVersion(effectiveTo: EffectiveFrom.AddMonths(1));

        Assert.Throws<DomainValidationException>(() =>
            version.CloseAt(EffectiveFrom.AddMonths(2)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CloseAt_WhenNotLaterThanEffectiveFrom_Throws(int dayOffset)
    {
        var version = CreateVersion();

        Assert.Throws<DomainValidationException>(() =>
            version.CloseAt(EffectiveFrom.AddDays(dayOffset)));
    }

    private static PlanVersion CreateVersion(
        int versionNo = 1,
        decimal priceAmount = 500000m,
        string currency = "vnd",
        DateTimeOffset? effectiveTo = null,
        IEnumerable<(Guid FeatureId, bool IsEnabled)>? features = null,
        IEnumerable<(Guid QuotaId, decimal LimitValue)>? quotas = null) =>
        PlanVersion.Create(
            Guid.NewGuid(),
            versionNo,
            priceAmount,
            currency,
            BillingPeriod.MONTHLY,
            EffectiveFrom,
            effectiveTo,
            DateTimeOffset.UtcNow,
            features ?? [],
            quotas ?? []);
}
