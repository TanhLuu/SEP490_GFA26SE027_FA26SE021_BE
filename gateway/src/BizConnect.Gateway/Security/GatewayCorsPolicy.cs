using Microsoft.AspNetCore.Cors.Infrastructure;

namespace BizConnect.Gateway.Security;

public static class GatewayCorsPolicy
{
    public const string Name = "BrowserClients";

    public static CorsPolicy Create(IConfiguration configuration)
    {
        var normalized = Origins(configuration, "Cors:AllowedOrigins");
        // Association portals: any single DNS label in front of these exact origins (same scheme and port),
        // e.g. "https://bizconnect.vn" admits "https://hoabinh.bizconnect.vn". Configuration, never a wildcard string.
        var portals = Origins(configuration, "Cors:AllowedSubdomainOrigins").Select(origin => new Uri(origin)).ToArray();
        // Empty configuration approves no origin. Bearer auth needs no cookies.
        return new CorsPolicyBuilder().WithOrigins(normalized)
            .SetIsOriginAllowed(origin => normalized.Contains(origin, StringComparer.OrdinalIgnoreCase) || IsPortal(origin, portals))
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
            .WithHeaders("Authorization", "Content-Type", "Accept", "X-Correlation-ID", "Idempotency-Key")
            // The protected document viewer reads how many pages a document has.
            .WithExposedHeaders("X-Page-Count")
            .Build();
    }

    private static string[] Origins(IConfiguration configuration, string key)
    {
        var normalized = new List<string>();
        foreach (var origin in configuration.GetSection(key).Get<string[]>() ?? [])
        {
            if (string.IsNullOrWhiteSpace(origin) || origin.Contains('*') || origin.EndsWith('/')
                || !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0
                || uri.UserInfo.Length != 0)
                throw new InvalidOperationException(key + " must contain exact HTTP(S) origins without wildcard, path, query, fragment or credentials.");
            normalized.Add(uri.GetLeftPart(UriPartial.Authority));
        }
        return normalized.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static bool IsPortal(string origin, IReadOnlyCollection<Uri> portals)
    {
        if (portals.Count == 0 || !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.AbsolutePath != "/" ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0) return false;
        foreach (var portal in portals)
        {
            var suffix = "." + portal.IdnHost;
            if (!string.Equals(uri.Scheme, portal.Scheme, StringComparison.OrdinalIgnoreCase) || uri.Port != portal.Port ||
                !uri.IdnHost.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
            var label = uri.IdnHost[..^suffix.Length];
            // Exactly one lowercase DNS label: no nested subdomains, no empty or malformed labels.
            if (label.Length is >= 1 and <= 63 && !label.Contains('.') && label[0] != '-' && label[^1] != '-' &&
                label.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')) return true;
        }
        return false;
    }
}
