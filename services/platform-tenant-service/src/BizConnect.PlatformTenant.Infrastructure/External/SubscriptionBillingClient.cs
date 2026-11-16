using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;

namespace BizConnect.PlatformTenant.Infrastructure.External;

public sealed class SubscriptionBillingClient(PlatformMachineClient billing) : ISubscriptionBillingClient
{
    private const string ReadScope = "billing.platform-subscription.read";
    private const string PayScope = ReadScope + " billing.platform-subscription.pay";

    public Task<JsonElement> GetInvoiceAsync(Guid tenant, Guid subscription, CancellationToken ct) =>
        SendAsync(HttpMethod.Get, InvoicePath(subscription), tenant, ReadScope, null, ct);

    public Task<JsonElement> CreatePaymentAsync(Guid tenant, Guid subscription, InitialPaymentRequest request, CancellationToken ct) =>
        SendAsync(HttpMethod.Post, InvoicePath(subscription) + "/payment-intents", tenant, PayScope, request, ct);

    public Task<JsonElement> RefreshPaymentAsync(Guid tenant, Guid subscription, Guid intent, CancellationToken ct) =>
        SendAsync(HttpMethod.Post, InvoicePath(subscription) + $"/payment-intents/{intent:D}/refresh", tenant, PayScope, null, ct);

    private static string InvoicePath(Guid subscription) =>
        $"api/internal/billing/platform-subscription-invoices/by-source/{subscription:D}";

    private async Task<JsonElement> SendAsync(HttpMethod method, string path, Guid tenant, string scopes, object? body, CancellationToken ct)
    {
        try { return await billing.SendAsync("Billing", method, path + $"?tenantId={tenant:D}", tenant, scopes, body, ct); }
        catch (HttpRequestException) { throw new ServiceUnavailableException("Initial billing is temporarily unavailable."); }
    }
}
