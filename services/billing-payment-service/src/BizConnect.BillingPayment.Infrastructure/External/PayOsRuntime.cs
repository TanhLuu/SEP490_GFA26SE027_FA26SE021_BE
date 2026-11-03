using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Policies;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace BizConnect.BillingPayment.Infrastructure.External;
/// <summary>
/// PayOS destinations from configuration: `PayOS:BaseUrl` (default https://api-merchant.payos.vn), `PayOS:ReturnUrl`,
/// `PayOS:CancelUrl`, and for platform subscriptions `PayOS:PlatformClientId` + `PayOS:PlatformSecretReference`.
/// </summary>
public sealed class PayOsRuntime(IConfiguration configuration, IHostEnvironment environment, IMerchantCredentialSource? merchants = null) : IPayOsRuntime
{
    public PayOsDestination ForBrowser(PayOsDestination destination, string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin))
            return destination;
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var browser) || browser.AbsolutePath != "/" || browser.Query.Length != 0 || browser.Fragment.Length != 0 || browser.UserInfo.Length != 0 || origin.Any(char.IsControl))
            throw new BillingException(422, "PAYOS_RETURN_ORIGIN_NOT_ALLOWED");
        var canonical = destination.ReturnUrl;
        var exact = browser.GetLeftPart(UriPartial.Authority) == canonical.GetLeftPart(UriPartial.Authority);
        var configured = configuration.GetSection("PayOS:AllowedWebOrigins").GetChildren().Any(item => item.Value == browser.GetLeftPart(UriPartial.Authority));
        var tenant = browser.Scheme == canonical.Scheme && browser.Port == canonical.Port && configuration.GetSection("PayOS:TenantBaseDomains").GetChildren().Any(item => !string.IsNullOrWhiteSpace(item.Value) && browser.Host.EndsWith("." + item.Value, StringComparison.OrdinalIgnoreCase) && !browser.Host[..^(item.Value.Length + 1)].Contains('.'));
        if (!(exact || configured || tenant) || !(browser.Scheme == "https" || environment.IsDevelopment() && browser.Scheme == "http" && (browser.IsLoopback || browser.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))))
            throw new BillingException(422, "PAYOS_RETURN_ORIGIN_NOT_ALLOWED");
        Uri AtOrigin(Uri callback) => new UriBuilder(callback)
        {
            Scheme = browser.Scheme,
            Host = browser.Host,
            Port = browser.Port
        }.Uri;
        return destination with
        {
            ReturnUrl = AtOrigin(destination.ReturnUrl),
            CancelUrl = AtOrigin(destination.CancelUrl)
        };
    }

    public async Task<PayOsDestination> PlatformAsync(CancellationToken ct)
    {
        if (merchants is not null && await merchants.CurrentPlatformAsync(BizConnect.BillingPayment.Domain.Enums.PaymentProvider.PAYOS, ct)is { } stored)
            return await DestinationAsync(stored.MerchantId, MerchantReferences.Of(stored.MerchantCredentialId), ct);
        return await LegacyPlatformAsync(ct);
    }

    public async Task<PayOsDestination> LegacyPlatformAsync(CancellationToken ct)
    {
        var client = configuration["PayOS:PlatformClientId"];
        var reference = configuration["PayOS:PlatformSecretReference"];
        if (string.IsNullOrWhiteSpace(client) || string.IsNullOrWhiteSpace(reference))
            throw new BillingException(422, "PLATFORM_PAYOS_CONFIGURATION_NOT_AVAILABLE");
        return await DestinationAsync(client, reference, ct);
    }

    public Task<PayOsDestination> DestinationAsync(string clientId, string reference, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!ConfigurationRules.Destination(clientId) || clientId.Length > 100 || !ConfigurationRules.SecretReference(reference))
            throw new BillingException(422, "PAYOS_DESTINATION_INVALID");
        var endpoint = configuration["PayOS:BaseUrl"] ?? "https://api-merchant.payos.vn/";
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var api) || api.Scheme != "https" || api.UserInfo.Length != 0 || api.AbsolutePath != "/" || api.Query.Length != 0 || api.Fragment.Length != 0)
            throw new BillingException(503, "PAYOS_ENDPOINT_INVALID");
        return Task.FromResult(new PayOsDestination(clientId, reference, api, Callback(configuration["PayOS:ReturnUrl"]), Callback(configuration["PayOS:CancelUrl"])));
    }

    // Browser redirects after checkout. HTTPS, or plain HTTP only for a loopback Web app in Development.
    private Uri Callback(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.UserInfo.Length != 0 || value!.Length > 1000 || value.Any(char.IsControl) || uri.Fragment.Length != 0 || !(uri.Scheme == "https" || environment.IsDevelopment() && uri.Scheme == "http" && uri.IsLoopback))
            throw new BillingException(422, "PAYOS_CALLBACK_CONFIGURATION_INVALID");
        return uri;
    }
}

/// <summary>`PayOSCredentials:{n}:Reference|ClientId|ApiKey|ChecksumKey`; references resolve by exact match only.</summary>
public sealed class ConfigurationPayOsSecretResolver(IConfiguration configuration, IMerchantCredentialSource? merchants = null) : IPayOsSecretResolver
{
    public async Task<PayOsCredentials> ResolveAsync(string reference, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (reference.StartsWith(MerchantReferences.Prefix, StringComparison.Ordinal))
            return merchants is not null ? await merchants.PayOsAsync(reference, ct) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE") : throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        var matches = configuration.GetSection("PayOSCredentials").GetChildren().Where(x => x["Reference"] == reference).Take(2).ToArray();
        if (matches.Length != 1)
            throw new BillingException(422, "PAYOS_CREDENTIAL_NOT_CONFIGURED");
        var entry = matches[0];
        var client = entry["ClientId"];
        var api = entry["ApiKey"];
        var checksum = entry["ChecksumKey"];
        if (new[]
        {
            client,
            api,
            checksum
        }.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 256 || x.Any(char.IsControl)))
            throw new BillingException(422, "PAYOS_CREDENTIAL_NOT_CONFIGURED");
        return new PayOsCredentials(client!, api!, checksum!);
    }
}
