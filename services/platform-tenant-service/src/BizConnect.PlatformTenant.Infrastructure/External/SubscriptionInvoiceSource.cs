using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.SubscriptionInvoices;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;

namespace BizConnect.PlatformTenant.Infrastructure.External;

public sealed class SubscriptionInvoiceSource(ISubscriptionBillingClient billing) : ISubscriptionInvoiceSource
{
    public async Task<SubscriptionInvoice> GetAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct)
    {
        var detail = await billing.GetInvoiceAsync(tenantId, subscriptionId, ct);
        var invoice = detail.GetProperty("invoice");
        return new(invoice.GetProperty("invoiceId").GetGuid(), invoice.GetProperty("sourceType").GetString(), invoice.GetProperty("sourceId").GetGuid(),
            invoice.GetProperty("tenantId").GetGuid(), invoice.GetProperty("payerType").GetString(), invoice.GetProperty("payerId").GetGuid(),
            invoice.GetProperty("payeeType").GetString(), invoice.GetProperty("payeeId").ValueKind != JsonValueKind.Null,
            invoice.GetProperty("status").GetString(), invoice.GetProperty("paidAmount").GetDecimal(), invoice.GetProperty("totalAmount").GetDecimal());
    }
}
