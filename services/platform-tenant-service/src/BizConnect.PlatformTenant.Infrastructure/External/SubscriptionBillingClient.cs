using System.Net;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.External;

public sealed class SubscriptionBillingClient(PlatformMachineClient billing, ILogger<SubscriptionBillingClient> logger) : ISubscriptionBillingClient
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
        catch (HttpRequestException error)
        {
            // The caller still gets 503, but the log names the actual cause so a misconfigured machine can be fixed quickly.
            logger.LogWarning(error, "Initial billing call {Method} {Path} failed: {Cause}", method, path, Cause(error));
            throw new ServiceUnavailableException("Initial billing is temporarily unavailable.");
        }
    }

    private static string Cause(HttpRequestException error) => error.StatusCode switch
    {
        null => $"Billing is unreachable ({error.Message}). Check that billing-payment-service is running at PlatformIntegration:BillingBaseUrl and that the HTTPS development certificate is trusted (dotnet dev-certs https --trust).",
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            $"{error.Message} Billing rejected the Platform service token; run deploy/local-dev/Configure-LocalDevelopment.ps1 and restart Platform and Billing so both use the same machine key.",
        HttpStatusCode.ServiceUnavailable when error.Message.StartsWith("Service ", StringComparison.Ordinal) =>
            $"{error.Message} Platform has no PlatformIntegration:BillingBaseUrl or PlatformServiceCredentials; run deploy/local-dev/Configure-LocalDevelopment.ps1.",
        _ => error.Message
    };
}
