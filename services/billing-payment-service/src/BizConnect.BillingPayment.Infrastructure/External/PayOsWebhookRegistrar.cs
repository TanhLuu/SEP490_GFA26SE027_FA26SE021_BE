using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.Extensions.Configuration;

namespace BizConnect.BillingPayment.Infrastructure.External;
/// <summary>
/// Registers `PayOS:WebhookUrl` on a merchant account via PayOS `POST /confirm-webhook`. PayOS answers only after
/// it has delivered a test notification to that URL, so the Billing webhook must already be publicly reachable.
/// Never logs or returns raw provider bodies or credentials.
/// </summary>
public sealed class PayOsWebhookRegistrar(HttpClient http, IConfiguration configuration) : IWebhookRegistrar
{
    private string? Raw => configuration["PayOS:WebhookUrl"];

    public async Task<string> RegisterAsync(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct)
    {
        if (provider != PaymentProvider.PAYOS || string.IsNullOrWhiteSpace(Raw))
            return WebhookRegistration.NotConfigured;
        if (Configured()is not { } webhook)
            return WebhookRegistration.InvalidUrl;
        var endpoint = configuration["PayOS:BaseUrl"] ?? "https://api-merchant.payos.vn/";
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var api) || api.Scheme != "https" || api.UserInfo.Length != 0 || api.AbsolutePath != "/" || api.Query.Length != 0 || api.Fragment.Length != 0)
            return WebhookRegistration.Unavailable;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(api, "confirm-webhook"))
        {
            Content = JsonContent.Create(new { webhookUrl = webhook.AbsoluteUri })
        };
        request.Headers.Add("x-client-id", merchant);
        request.Headers.Add("x-api-key", keys.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return WebhookRegistration.Rejected;
            var json = await response.Content.ReadAsStringAsync(ct);
            if (json.Length > 65536)
                return WebhookRegistration.Unavailable;
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String && code.GetString() == "00" ? WebhookRegistration.Registered : WebhookRegistration.Rejected;
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            return WebhookRegistration.Unavailable;
        }
        catch (HttpRequestException)
        {
            return WebhookRegistration.Unavailable;
        }
        catch (JsonException)
        {
            return WebhookRegistration.Unavailable;
        }
    }

    // PayOS must reach it from the internet: public HTTPS only, never loopback. A save never fails because of it.
    private Uri? Configured()
    {
        var value = Raw;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.IsLoopback || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || value.Length > 1000)
            return null;
        return uri;
    }
}
