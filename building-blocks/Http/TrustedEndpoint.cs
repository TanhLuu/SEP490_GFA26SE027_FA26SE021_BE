namespace BizConnect.Http;

/// <summary>Reason a configured outbound service base URL was rejected. Callers map it to their own error type,
/// code and message; the shared helper never throws.</summary>
public enum TrustedEndpointFailure
{
    None,
    NotAbsoluteUri,
    Scheme,
    Path,
    UserInfo,
    Query,
    Fragment,
    Authority
}

/// <summary>Rules for <see cref="TrustedEndpoint.TryResolve"/>. Every option defaults to the strictest rule so a caller
/// only relaxes what its original inline check relaxed.</summary>
public sealed record TrustedEndpointOptions
{
    /// <summary>HTTPS only, root path, no user-info/query/fragment, authority must equal the configured allowed authority.</summary>
    public static TrustedEndpointOptions HttpsOnly { get; } = new();

    /// <summary>Same as <see cref="HttpsOnly"/> without the allowed-authority comparison (the caller has no authority key).</summary>
    public static TrustedEndpointOptions HttpsOnlyWithoutAuthority { get; } = new() { RequireAllowedAuthority = false };

    /// <summary>The caller's own opt-in for plain HTTP on loopback or an allowed local host; only effective together with
    /// <see cref="IsDevelopment"/>.</summary>
    public bool AllowLocalHttp { get; init; }

    /// <summary>True when the host runs in the Development environment. Plain HTTP is never accepted outside it.</summary>
    public bool IsDevelopment { get; init; }

    /// <summary>Extra host names (besides loopback) allowed over plain HTTP in Development, e.g. a Compose service name.</summary>
    public IReadOnlyList<string> LocalHosts { get; init; } = [];

    /// <summary>Comparison of the URI authority with the configured allowed authority. Defaults to case-insensitive;
    /// a caller whose original check compared ordinally passes <see cref="StringComparison.Ordinal"/> to stay stricter.</summary>
    public StringComparison AuthorityComparison { get; init; } = StringComparison.OrdinalIgnoreCase;

    public bool RequireAllowedAuthority { get; init; } = true;

    public bool RequireRootPath { get; init; } = true;

    public bool RejectUserInfo { get; init; } = true;

    public bool RejectQuery { get; init; } = true;

    public bool RejectFragment { get; init; } = true;
}

/// <summary>Validates a configured outbound service base URL before a call is made (SSRF guard): absolute URI, HTTPS
/// (or plain HTTP only in Development when the caller opted in and the target is loopback or an allowed local host),
/// root path, no user-info/query/fragment, and an authority equal to the configured allowlist entry.</summary>
public static class TrustedEndpoint
{
    public static bool TryResolve(string? baseUrl, string? allowedAuthority, TrustedEndpointOptions options, out Uri uri) =>
        TryResolve(baseUrl, allowedAuthority, options, out uri, out _);

    /// <summary>Same as <see cref="TryResolve(string?, string?, TrustedEndpointOptions, out Uri)"/> and reports why the URL
    /// was rejected, for callers that keep distinct error paths per rule.</summary>
    public static bool TryResolve(string? baseUrl, string? allowedAuthority, TrustedEndpointOptions options, out Uri uri, out TrustedEndpointFailure failure)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var candidate))
        {
            uri = null!;
            failure = TrustedEndpointFailure.NotAbsoluteUri;
            return false;
        }

        failure = Validate(candidate, allowedAuthority, options);
        if (failure != TrustedEndpointFailure.None)
        {
            uri = null!;
            return false;
        }

        uri = candidate;
        return true;
    }

    private static TrustedEndpointFailure Validate(Uri candidate, string? allowedAuthority, TrustedEndpointOptions options)
    {
        var secure = candidate.Scheme == Uri.UriSchemeHttps;
        var local = options.AllowLocalHttp && options.IsDevelopment && candidate.Scheme == Uri.UriSchemeHttp &&
            (candidate.IsLoopback || HostListed(candidate.Host, options.LocalHosts));
        if (!secure && !local)
            return TrustedEndpointFailure.Scheme;
        if (options.RequireRootPath && candidate.AbsolutePath != "/")
            return TrustedEndpointFailure.Path;
        if (options.RejectUserInfo && candidate.UserInfo.Length != 0)
            return TrustedEndpointFailure.UserInfo;
        if (options.RejectQuery && candidate.Query.Length != 0)
            return TrustedEndpointFailure.Query;
        if (options.RejectFragment && candidate.Fragment.Length != 0)
            return TrustedEndpointFailure.Fragment;
        if (options.RequireAllowedAuthority &&
            (string.IsNullOrWhiteSpace(allowedAuthority) || !string.Equals(candidate.Authority, allowedAuthority, options.AuthorityComparison)))
            return TrustedEndpointFailure.Authority;
        return TrustedEndpointFailure.None;
    }

    private static bool HostListed(string host, IReadOnlyList<string> localHosts)
    {
        for (var i = 0; i < localHosts.Count; i++)
            if (string.Equals(host, localHosts[i], StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
