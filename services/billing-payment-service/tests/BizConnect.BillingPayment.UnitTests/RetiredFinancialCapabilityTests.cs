using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class RetiredFinancialCapabilityTests
{
    [Fact]
    public void RemovedCapability_HasNoProviderPortEventOrPersistedModel()
    {
        Assert.DoesNotContain(typeof(IPayOsClient).GetMethods(), method =>
            method.Name.Contains("Refund", StringComparison.OrdinalIgnoreCase));
        Assert.False(DeliveryRules.SupportedOutbox("billing.refund.status_changed.v1", 1));
        Assert.False(Enum.TryParse<TransactionType>("REFUND", out _));
        Assert.False(Enum.TryParse<InvoiceStatus>("REFUNDED", out _));
        using var db = new BillingPaymentDbContext(new DbContextOptionsBuilder<BillingPaymentDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only;Username=model_only;Password=not-used").Options);
        Assert.DoesNotContain(db.Model.GetEntityTypes(), entity => entity.GetTableName() == "Refund");
    }
}
