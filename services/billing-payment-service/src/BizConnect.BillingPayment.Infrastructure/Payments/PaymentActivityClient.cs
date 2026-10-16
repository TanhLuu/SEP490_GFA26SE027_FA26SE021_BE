using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

public sealed class PaymentActivityClient(HttpClient http, IConfiguration config, TimeProvider clock) : IPaymentActivityGuard, ITenantActivityGuard
{
    public async Task EnsureAsync(Invoice invoice, CancellationToken ct)
    {
        var tenantStatus = await StatusAsync("Platform", "platform-tenant-service", "tenants", invoice.TenantId, ct);
        var platformPurchase = invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION;
        BillingActor.Require(tenantStatus == "ACTIVE" || platformPurchase && tenantStatus is "PENDING" or "PROVISIONING",
            409, "TENANT_ON_HOLD");
        if (invoice.PayerType == PayerType.COMPANY)
            BillingActor.Require(await StatusAsync("Company", "company-membership-service", "companies", invoice.PayerId, ct) == "ACTIVE",
                409, "PAYER_ON_HOLD");
    }

    public async Task EnsureTenantAsync(Guid tenantId, CancellationToken ct) =>
        BillingActor.Require(await StatusAsync("Platform", "platform-tenant-service", "tenants", tenantId, ct) == "ACTIVE", 409, "TENANT_ON_HOLD");

    private async Task<string> StatusAsync(string authority, string audience, string kind, Guid id, CancellationToken ct)
    {
        try
        {
            if (id == Guid.Empty || !Uri.TryCreate(config[$"ActivityAuthorities:{authority}BaseUrl"], UriKind.Absolute, out var uri)
                || uri.Scheme != "https" || !string.Equals(uri.Authority, config[$"ActivityAuthorities:{authority}AllowedAuthority"], StringComparison.OrdinalIgnoreCase)
                || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0) throw Unavailable();
            using var rsa = RSA.Create();
            rsa.ImportFromPem(config["BillingActivityAuthentication:PrivateKeyPem"] ?? "");
            var kid = config["BillingActivityAuthentication:KeyId"];
            var issuer = config["BillingActivityAuthentication:Issuer"];
            if (rsa.KeySize < 2048 || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(issuer)) throw Unavailable();
            var epoch = clock.GetUtcNow().ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer, Audience = audience, TokenType = "JWT",
                Claims = new Dictionary<string, object> { ["sub"] = "billing-payment-service", ["service"] = "billing-payment-service",
                    ["scope"] = "payments.activity.read", ["resource_id"] = id.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"),
                    ["iat"] = epoch, ["nbf"] = epoch, ["exp"] = epoch + 120 },
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
            });
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(uri, $"api/internal/payments/{kind}/{id:D}/activity"));
            request.Headers.Authorization = new("Bearer", token);
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) throw Unavailable();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root = document.RootElement;
            if (root.GetProperty("resourceId").GetGuid() != id || !root.GetProperty("version").TryGetInt64(out var version) || version < 0)
                throw Unavailable();
            var status = root.GetProperty("status").GetString();
            if (status is not ("ACTIVE" or "SUSPENDED" or "DEACTIVATED" or "PENDING_VERIFICATION" or "PENDING" or "PROVISIONING" or "CLOSING" or "CLOSED")) throw Unavailable();
            return status;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or CryptographicException or ArgumentException)
        { throw Unavailable(); }
    }
    private static BillingException Unavailable() => new(503, "PAYMENT_ACTIVITY_UNAVAILABLE");
}
