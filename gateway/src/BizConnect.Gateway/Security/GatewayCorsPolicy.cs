using Microsoft.AspNetCore.Cors.Infrastructure;

namespace BizConnect.Gateway.Security;

public static class GatewayCorsPolicy
{
    public const string Name = "BrowserClients";

    public static CorsPolicy Create(IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        var normalized = new List<string>();
        foreach (var origin in origins)
        {
            if (string.IsNullOrWhiteSpace(origin) || origin.Contains('*') || origin.EndsWith('/')
                || !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0
                || uri.UserInfo.Length != 0)
                throw new InvalidOperationException("Cors:AllowedOrigins must contain exact HTTP(S) origins without wildcard, path, query, fragment or credentials.");
            normalized.Add(uri.GetLeftPart(UriPartial.Authority));
        }
        // Empty configuration approves no origin. Bearer auth needs no cookies.
        return new CorsPolicyBuilder().WithOrigins(normalized.Distinct().ToArray())
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
            .WithHeaders("Authorization", "Content-Type", "Accept", "X-Correlation-ID", "Idempotency-Key")
            .Build();
    }
}
