using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class TenantSubscriptionTests
{
    private static readonly DateTimeOffset StartsAt =
        new(2027, 1, 31, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(BillingPeriod.MONTHLY, 2027, 2, 28)]
    [InlineData(BillingPeriod.QUARTERLY, 2027, 4, 30)]
    [InlineData(BillingPeriod.YEARLY, 2028, 1, 31)]
    public void CreateInitial_CalculatesCalendarTerm(
        BillingPeriod billingPeriod,
        int expectedYear,
        int expectedMonth,
        int expectedDay)
    {
        var subscription = TenantSubscription.CreateInitial(
            Guid.NewGuid(),
            Guid.NewGuid(),
            billingPeriod,
            StartsAt);

        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, subscription.Status);
        Assert.Null(subscription.BillingInvoiceId);
        Assert.False(subscription.AutoRenew);
        Assert.Equal(StartsAt, subscription.StartsAt);
        Assert.Equal(expectedYear, subscription.EndsAt.Year);
        Assert.Equal(expectedMonth, subscription.EndsAt.Month);
        Assert.Equal(expectedDay, subscription.EndsAt.Day);
        Assert.True(subscription.EndsAt > subscription.StartsAt);
    }

    [Fact]
    public void ConfirmVerifiedPayment_SameInvoiceIsIdempotent_DifferentInvoiceThrows()
    {
        var subscription = CreateInitial(BillingPeriod.MONTHLY);
        var invoiceId = Guid.NewGuid();

        Assert.True(subscription.ConfirmVerifiedPayment(invoiceId, StartsAt.AddDays(1)));
        Assert.False(subscription.ConfirmVerifiedPayment(invoiceId, StartsAt.AddDays(2)));
        Assert.Equal(invoiceId, subscription.BillingInvoiceId);
        Assert.Throws<DomainValidationException>(() =>
            subscription.ConfirmVerifiedPayment(Guid.NewGuid(), StartsAt.AddDays(2)));
    }

    [Theory]
    [InlineData(BillingPeriod.MONTHLY, 2027, 3, 5)]
    [InlineData(BillingPeriod.QUARTERLY, 2027, 5, 5)]
    [InlineData(BillingPeriod.YEARLY, 2028, 2, 5)]
    public void Activate_ShiftsTermFromActivationTimestamp(
        BillingPeriod billingPeriod,
        int expectedYear,
        int expectedMonth,
        int expectedDay)
    {
        var subscription = CreateInitial(billingPeriod);
        subscription.ConfirmVerifiedPayment(Guid.NewGuid(), StartsAt.AddDays(1));
        var activationTime = new DateTimeOffset(2027, 2, 5, 10, 0, 0, TimeSpan.Zero);

        Assert.True(subscription.Activate(activationTime, billingPeriod));

        Assert.Equal(TenantSubscriptionStatus.ACTIVE, subscription.Status);
        Assert.Equal(activationTime, subscription.StartsAt);
        Assert.Equal(expectedYear, subscription.EndsAt.Year);
        Assert.Equal(expectedMonth, subscription.EndsAt.Month);
        Assert.Equal(expectedDay, subscription.EndsAt.Day);
        var end = subscription.EndsAt;
        Assert.False(subscription.Activate(activationTime.AddDays(1), billingPeriod));
        Assert.Equal(activationTime, subscription.StartsAt);
        Assert.Equal(end, subscription.EndsAt);
    }

    [Fact]
    public void Activate_WithoutVerifiedPayment_Throws()
    {
        var subscription = CreateInitial(BillingPeriod.MONTHLY);

        Assert.Throws<DomainValidationException>(() =>
            subscription.Activate(StartsAt.AddDays(1), BillingPeriod.MONTHLY));
    }

    private static TenantSubscription CreateInitial(BillingPeriod billingPeriod) =>
        TenantSubscription.CreateInitial(
            Guid.NewGuid(),
            Guid.NewGuid(),
            billingPeriod,
            StartsAt);
}
