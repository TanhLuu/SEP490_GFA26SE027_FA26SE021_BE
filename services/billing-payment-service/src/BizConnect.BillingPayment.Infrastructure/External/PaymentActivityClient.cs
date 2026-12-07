using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.BillingPayment.Infrastructure.External;
public sealed class PaymentActivityClient(HttpClient http, IConfiguration config, TimeProvider clock) : IPaymentActivityGuard, ITenantActivityGuard,
    BizConnect.BillingPayment.Application.Features.FinanceWorkspace.IFinanceTenantLookup
{
    public async Task EnsureAsync(Invoice invoice, CancellationToken ct)
    {
        var tenantStatus = await StatusAsync("Platform", "platform-tenant-service", "tenants", invoice.TenantId, ct);
        var platformPurchase = invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION;
        BillingActor.Require(tenantStatus == "ACTIVE" || platformPurchase && tenantStatus is "PENDING" or "PROVISIONING", 409, "TENANT_ON_HOLD");
        if (invoice.PayerType == PayerType.COMPANY)
            BillingActor.Require(await StatusAsync("Company", "company-membership-service", "companies", invoice.PayerId, ct) == "ACTIVE", 409, "PAYER_ON_HOLD");
    }

    public async Task EnsureTenantAsync(Guid tenantId, CancellationToken ct) => BillingActor.Require(await StatusAsync("Platform", "platform-tenant-service", "tenants", tenantId, ct) == "ACTIVE", 409, "TENANT_ON_HOLD");
    private async Task<string> StatusAsync(string authority, string audience, string kind, Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) throw Unavailable();
        using var document = await ReadAsync(authority, audience, $"api/internal/payments/{kind}/{id:D}/activity",
            "payments.activity.read", "resource_id", id.ToString("D"), ct);
        try
        {
            var root = document.RootElement;
            if (root.GetProperty("resourceId").GetGuid() != id || !root.GetProperty("version").TryGetInt64(out var version) || version < 0)
                throw Unavailable();
            var status = root.GetProperty("status").GetString() ?? throw Unavailable();
            var validStatus = kind == "companies"
                ? status is "ACTIVE" or "SUSPENDED" or "PENDING_VERIFICATION"
                : status is "ACTIVE" or "SUSPENDED" or "DEACTIVATED" or "PENDING_VERIFICATION" or "PENDING" or "PROVISIONING" or "CLOSING" or "CLOSED";
            if (!validStatus) throw Unavailable();
            return status;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { throw Unavailable(); }
    }

    public async Task<IReadOnlyList<Guid>> SearchAsync(string search, CancellationToken ct)
    {
        var binding = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(search)));
        using var document = await ReadAsync("Platform", "platform-tenant-service", "api/internal/billing/tenant-search?search=" + Uri.EscapeDataString(search),
            "payments.finance.read", "query_hash", binding, ct);
        try
        {
            var ids = document.RootElement.EnumerateArray().Select(x => x.GetGuid()).ToArray();
            BillingActor.Require(ids.Length <= 10000 && !ids.Contains(Guid.Empty) && ids.Distinct().Count() == ids.Length, 503, "FINANCE_TENANT_LOOKUP_UNAVAILABLE");
            return ids;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException) { throw Unavailable(); }
    }

    private async Task<JsonDocument> ReadAsync(string authority, string audience, string path, string scope, string bindingClaim, string binding, CancellationToken ct)
    {
        try
        {
            if (!Uri.TryCreate(config[$"ActivityAuthorities:{authority}BaseUrl"], UriKind.Absolute, out var uri) || uri.Scheme != "https" || !string.Equals(uri.Authority, config[$"ActivityAuthorities:{authority}AllowedAuthority"], StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                throw Unavailable();
            using var rsa = RSA.Create();
            rsa.ImportFromPem(config["BillingActivityAuthentication:PrivateKeyPem"] ?? "");
            var kid = config["BillingActivityAuthentication:KeyId"];
            var issuer = config["BillingActivityAuthentication:Issuer"];
            if (rsa.KeySize < 2048 || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(issuer))
                throw Unavailable();
            var epoch = clock.GetUtcNow().ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler
            {
                SetDefaultTimesOnTokenCreation = false
            }.CreateToken(new SecurityTokenDescriptor { Issuer = issuer, Audience = audience, TokenType = "JWT", Claims = new Dictionary<string, object> { ["sub"] = "billing-payment-service", ["service"] = "billing-payment-service", ["scope"] = scope, [bindingClaim] = binding, ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = epoch, ["nbf"] = epoch, ["exp"] = epoch + 120 }, SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256) });
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(uri, path));
            request.Headers.Authorization = new("Bearer", token);
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == System.Net.HttpStatusCode.BadRequest && scope == "payments.finance.read")
                throw new BillingException(400, "FINANCE_SEARCH_TOO_BROAD");
            if (!response.IsSuccessStatusCode)
                throw Unavailable();
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw Unavailable();
        }
        catch (Exception error)when (error is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or CryptographicException or ArgumentException)
        {
            throw Unavailable();
        }
    }

    private static BillingException Unavailable() => new(503, "PAYMENT_ACTIVITY_UNAVAILABLE");
}
