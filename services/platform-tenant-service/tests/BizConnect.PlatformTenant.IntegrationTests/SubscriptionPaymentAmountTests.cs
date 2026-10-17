using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class SubscriptionPaymentAmountTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    [InlineData(1000.5)]
    [InlineData(50000001)]
    public void UnpayablePlanCannotEmitAnInvoiceRequest(decimal amount)
    {
        var now = DateTimeOffset.UtcNow;
        var plan = PlanVersion.Create(Guid.NewGuid(), 1, amount, BillingPeriod.MONTHLY, now, null, now, [], []);
        var subscription = TenantSubscription.CreateInitial(Guid.NewGuid(), plan.PlanVersionId, BillingPeriod.MONTHLY, now);
        Assert.Throws<ApplicationValidationException>(() => SubscriptionInvoiceRequest.Create(subscription, plan, now));
    }
    [Theory]
    [InlineData(1000)]
    [InlineData(50000000)]
    public void PayOsBoundaryAmountsCanEmitAnInvoiceRequest(decimal amount)
    {
        var now = DateTimeOffset.UtcNow;
        var plan = PlanVersion.Create(Guid.NewGuid(), 1, amount, BillingPeriod.MONTHLY, now, null, now, [], []);
        var subscription = TenantSubscription.CreateInitial(Guid.NewGuid(), plan.PlanVersionId, BillingPeriod.MONTHLY, now);
        Assert.NotNull(SubscriptionInvoiceRequest.Create(subscription, plan, now));
    }
}
