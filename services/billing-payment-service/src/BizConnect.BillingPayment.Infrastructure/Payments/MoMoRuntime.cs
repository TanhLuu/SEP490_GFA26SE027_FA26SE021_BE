using BizConnect.BillingPayment.Domain.Policies;
using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using Microsoft.Extensions.Configuration;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

public sealed class MoMoRuntime(IConfiguration configuration, IMoMoConfigurationSource source) : IMoMoRuntime
{
    public async Task<MoMoDestination> PlatformAsync(CancellationToken ct)
    {
        var settings = await source.PlatformAsync(ct);
        if (string.IsNullOrWhiteSpace(settings.PlatformMerchantReference) || string.IsNullOrWhiteSpace(settings.PlatformSecretReference))
            throw new BillingException(422, "PLATFORM_MOMO_CONFIGURATION_NOT_AVAILABLE");
        return await DestinationAsync(settings.PlatformMerchantReference, settings.PlatformSecretReference, ct);
    }
    public async Task<MoMoDestination> DestinationAsync(string merchant, string reference, CancellationToken ct)
    {
        var settings = await source.PlatformAsync(ct);
        if (!Regex.IsMatch(merchant, "^[A-Za-z0-9_-]{1,50}$", RegexOptions.CultureInvariant) || !ConfigurationRules.SecretReference(reference))
            throw new BillingException(422, "MOMO_DESTINATION_INVALID");
        var redirect = Callback(configuration["MoMo:RedirectUrl"]);
        var ipn = Callback(configuration["MoMo:IpnUrl"]);
        if (ipn.Query.Length != 0 || ipn.Fragment.Length != 0) throw new BillingException(422, "MOMO_CALLBACK_CONFIGURATION_INVALID");
        return new(merchant, reference, settings.BaseAddress, redirect, ipn);
    }
    private static Uri Callback(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.UserInfo.Length != 0 || value!.Length > 2000 || value.Any(char.IsControl))
            throw new BillingException(422, "MOMO_CALLBACK_CONFIGURATION_INVALID");
        return uri;
    }
}

public sealed class ConfigurationMoMoSecretResolver(IConfiguration configuration) : IMoMoSecretResolver
{
    public Task<MoMoCredentials> ResolveAsync(string reference, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // Exact reference comparison prevents secret-path traversal. No enumerable references/values enter APIs.
        var matches = configuration.GetSection("MoMoCredentials").GetChildren().Where(x => x["Reference"] == reference).Take(2).ToArray();
        if (matches.Length != 1) throw new BillingException(422, "MOMO_CREDENTIAL_NOT_CONFIGURED");
        var entry = matches[0];
        var access = entry?["AccessKey"]; var secret = entry?["SecretKey"];
        if (string.IsNullOrWhiteSpace(access) || string.IsNullOrWhiteSpace(secret) || access.Length > 256 || secret.Length > 512 ||
            access.Any(char.IsControl) || secret.Any(char.IsControl))
            throw new BillingException(422, "MOMO_CREDENTIAL_NOT_CONFIGURED");
        return Task.FromResult(new MoMoCredentials(access, secret));
    }
}
