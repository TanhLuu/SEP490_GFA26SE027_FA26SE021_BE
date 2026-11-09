using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;

namespace BizConnect.Gateway.Security;

/// <summary>Additional host constraint only. Decoding a token here never authenticates a caller:
/// every downstream service still verifies signature, expiry, session and authorization.</summary>
public sealed class TenantHostBoundary : IDisposable
{
    private readonly HttpClient client;
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 512 });
    private readonly SemaphoreSlim lookupGate = new(1, 1);
    private readonly string[] domains;
    private readonly Uri? platform;
    private readonly Uri? iam;
    private readonly TimeSpan ttl;
    private readonly TimeProvider time;
    private static readonly Regex Label = new("^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$", RegexOptions.CultureInvariant);

    public TenantHostBoundary(HttpClient client, IConfiguration config, IWebHostEnvironment environment, TimeProvider? time = null)
    {
        this.client = client; this.time = time ?? TimeProvider.System;
        domains = config.GetSection("TenantHostRouting:BaseDomains").Get<string[]>()
            ?? (environment.IsDevelopment() ? ["localhost"] : []);
        domains = domains.Select(x => x.Trim().TrimEnd('.').ToLowerInvariant()).Distinct().ToArray();
        if (domains.Any(x => Uri.CheckHostName(x) != UriHostNameType.Dns || x.Contains('*')))
            throw new InvalidOperationException("TenantHostRouting:BaseDomains không hợp lệ.");
        var seconds = config.GetValue("TenantHostRouting:CacheSeconds", 15);
        if (seconds is < 1 or > 60) throw new InvalidOperationException("Cache hiệp hội phải trong khoảng 1–60 giây.");
        ttl = TimeSpan.FromSeconds(seconds);
        if (domains.Length == 0) return;
        var configured = config["TenantHostRouting:PlatformOrigin"];
        if (configured is null)
        {
            var route = config.GetSection("Routes").GetChildren().FirstOrDefault(x =>
                x["UpstreamPathTemplate"]?.StartsWith("/platform-tenant/", StringComparison.Ordinal) == true);
            if (route is not null) configured = $"{route["DownstreamScheme"]}://{route["DownstreamHostAndPorts:0:Host"]}:{route["DownstreamHostAndPorts:0:Port"]}";
        }
        if (configured is not null)
        {
            if (!Uri.TryCreate(configured, UriKind.Absolute, out var origin) || origin.AbsolutePath != "/"
                || origin.UserInfo.Length != 0 || origin.Query.Length != 0 || origin.Fragment.Length != 0
                || origin.Scheme != "https" && !(environment.IsDevelopment() && origin.Scheme == "http"
                    && (origin.IsLoopback || origin.Host == "platform-tenant-service")))
                throw new InvalidOperationException("Origin tra cứu hiệp hội không hợp lệ.");
            platform = origin;
        }
        var identityOrigin = config["TenantHostRouting:IamOrigin"];
        if (identityOrigin is null)
        {
            var route = config.GetSection("Routes").GetChildren().FirstOrDefault(x =>
                x["UpstreamPathTemplate"]?.StartsWith("/iam/", StringComparison.Ordinal) == true);
            if (route is not null) identityOrigin = $"{route["DownstreamScheme"]}://{route["DownstreamHostAndPorts:0:Host"]}:{route["DownstreamHostAndPorts:0:Port"]}";
        }
        if (identityOrigin is not null)
        {
            if (!Uri.TryCreate(identityOrigin, UriKind.Absolute, out var origin) || origin.AbsolutePath != "/"
                || origin.UserInfo.Length != 0 || origin.Query.Length != 0 || origin.Fragment.Length != 0
                || origin.Scheme != "https" && !(environment.IsDevelopment() && origin.Scheme == "http"
                    && (origin.IsLoopback || origin.Host == "iam-service")))
                throw new InvalidOperationException("Origin xác minh IAM không hợp lệ.");
            iam = origin;
        }
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        // Compare Host itself. Forwarded host/tenant headers cannot select this boundary.
        var host = context.Request.Host.Host.TrimEnd('.').ToLowerInvariant();
        var subdomain = domains.Select(domain => host.EndsWith('.' + domain, StringComparison.Ordinal)
            ? host[..^(domain.Length + 1)] : null).FirstOrDefault(x => x is not null);
        if (subdomain is null || IsPublic(context.Request.Path) || HttpMethods.IsOptions(context.Request.Method))
        { await next(context); return; }
        var authorization = context.Request.Headers.Authorization;
        if (authorization.Count == 0) { await next(context); return; }
        if (authorization.Count != 1 || !authorization[0]!.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        { await Problem(context, 401, "INVALID_ACCESS_TOKEN", "Phiên đăng nhập không hợp lệ."); return; }
        Guid? tenant;
        try { tenant = TenantClaim(authorization[0]![7..].Trim()); }
        catch (Exception error) when (error is JsonException or FormatException or ArgumentException)
        { await Problem(context, 401, "INVALID_ACCESS_TOKEN", "Phiên đăng nhập không hợp lệ."); return; }
        if (tenant is null)
        {
            // Current IAM session JWTs contain identity/session claims, not tenant_id.
            // Ask the self-only live authority instead of guessing from route, role or UI.
            // Never cache this answer: revoked sessions/assignments must take effect immediately.
            try { tenant = await LiveTenantAsync(authorization[0]![7..].Trim(), context.RequestAborted); }
            catch (IdentityRejected error)
            { await Problem(context, error.Status, "INVALID_ACCESS_TOKEN", "Phiên đăng nhập không còn hợp lệ."); return; }
            catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException
                || error is OperationCanceledException && !context.RequestAborted.IsCancellationRequested)
            { await Problem(context, 503, "TENANT_IDENTITY_UNAVAILABLE", "Chưa thể xác minh phiên đăng nhập. Vui lòng thử lại sau."); return; }
        }
        // Platform and multi-association Business sessions have no single association. On an association's host they may
        // still only address that association: a route or query naming another one is refused here.
        var addressed = AddressedTenants(context.Request);
        if (tenant is null && addressed.Count == 0) { await next(context); return; }
        if (!Label.IsMatch(subdomain))
        { await Problem(context, 403, "TENANT_HOST_MISMATCH", "Địa chỉ hiệp hội không khớp với phiên đăng nhập."); return; }
        Guid? siteTenant;
        try { siteTenant = await ResolveAsync(subdomain, context.RequestAborted); }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException
            || error is OperationCanceledException && !context.RequestAborted.IsCancellationRequested)
        { await Problem(context, 503, "TENANT_SITE_LOOKUP_UNAVAILABLE", "Chưa thể xác minh hiệp hội. Vui lòng thử lại sau."); return; }
        if (siteTenant is null || tenant is not null && siteTenant != tenant)
        { await Problem(context, 403, "TENANT_HOST_MISMATCH", "Bạn đang đăng nhập hiệp hội khác. Vui lòng mở đúng địa chỉ hiệp hội hoặc đổi phiên đăng nhập."); return; }
        if (addressed.Any(id => id != siteTenant))
        { await Problem(context, 403, "TENANT_HOST_MISMATCH", "Địa chỉ hiệp hội không khớp với hiệp hội được yêu cầu."); return; }
        await next(context);
    }

    /// <summary>Associations a request names: <c>…/tenants/{id}/…</c> path segments and <c>tenantId</c> query values.
    /// A malformed id is not an association reference (the downstream route rejects it).</summary>
    internal static IReadOnlyList<Guid> AddressedTenants(HttpRequest request)
    {
        var found = new List<Guid>();
        var segments = PublicInternalApiBoundary.Segments(request.Path);
        for (var i = 0; i + 1 < segments.Count; i++)
            if (segments[i].Equals("tenants", StringComparison.OrdinalIgnoreCase) && Guid.TryParse(segments[i + 1], out var id) && id != Guid.Empty)
                found.Add(id);
        foreach (var (key, values) in request.Query)
            if (key.Equals("tenantId", StringComparison.OrdinalIgnoreCase))
                foreach (var value in values)
                    if (Guid.TryParse(value, out var id) && id != Guid.Empty) found.Add(id);
        return found;
    }

    internal static bool IsPublic(PathString path)
    {
        var segments = PublicInternalApiBoundary.Segments(path);
        if (segments.Count < 2 || segments[0].Equals("health", StringComparison.OrdinalIgnoreCase)) return true;
        var normalized = "/" + string.Join('/', segments);
        if (normalized.Equals("/billing-payment/api/billing/payout-account/availability", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("/billing-payment/api/billing/payos/webhook", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("/b2b-networking/api/b2b/business-cards/resolve", StringComparison.OrdinalIgnoreCase)
            || segments.Count == 5 && segments[0] == "company-membership" && segments[1] == "api"
                && segments[2] == "companies" && Guid.TryParse(segments[3], out _) && segments[4] == "public-profile") return true;
        return segments.Count >= 3 && segments[1].Equals("api", StringComparison.OrdinalIgnoreCase)
            && (segments[2].Equals("public", StringComparison.OrdinalIgnoreCase)
                || segments[0].Equals("iam", StringComparison.OrdinalIgnoreCase) && segments[2].Equals("auth", StringComparison.OrdinalIgnoreCase));
    }

    private static Guid? TenantClaim(string token)
    {
        if (token.Length > 16384) throw new FormatException();
        var parts = token.Split('.');
        if (parts.Length != 3 || parts.Any(string.IsNullOrEmpty)) throw new FormatException();
        var data = parts[1].Replace('-', '+').Replace('_', '/');
        data = data.PadRight(data.Length + (4 - data.Length % 4) % 4, '=');
        using var document = JsonDocument.Parse(Convert.FromBase64String(data), new JsonDocumentOptions { MaxDepth = 16 });
        if (document.RootElement.ValueKind != JsonValueKind.Object) throw new FormatException();
        var claims = document.RootElement.EnumerateObject().Where(x => x.NameEquals("tenant_id")).ToArray();
        if (claims.Length == 0) return null;
        if (claims.Length != 1 || claims[0].Value.ValueKind != JsonValueKind.String
            || !Guid.TryParse(claims[0].Value.GetString(), out var id) || id == Guid.Empty) throw new FormatException();
        return id;
    }

    private sealed record Site(Guid TenantId, string Subdomain);
    private sealed record Access(string ScopeType, Guid? ScopeId);
    private sealed class IdentityRejected(int status) : Exception { public int Status { get; } = status; }
    private async Task<Guid?> LiveTenantAsync(string token, CancellationToken ct)
    {
        if (iam is null) throw new InvalidOperationException();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(iam, "api/accounts/me/tenant-access"));
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NoContent) return null;
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new IdentityRejected((int)response.StatusCode);
        response.EnsureSuccessStatusCode();
        var access = await response.Content.ReadFromJsonAsync<Access>(cancellationToken: ct);
        if (access is null || access.ScopeType != "TENANT" || access.ScopeId is null || access.ScopeId == Guid.Empty) throw new JsonException();
        return access.ScopeId;
    }
    private sealed record Entry(Guid? Tenant, DateTimeOffset Until);
    private async Task<Guid?> ResolveAsync(string subdomain, CancellationToken ct)
    {
        await lookupGate.WaitAsync(ct);
        try
        {
            if (cache.TryGetValue(subdomain, out Entry? entry) && entry!.Until > time.GetUtcNow()) return entry.Tenant;
            if (platform is null) throw new InvalidOperationException();
            using var response = await client.GetAsync(new Uri(platform, "api/public/tenant-sites/" + Uri.EscapeDataString(subdomain)), ct);
            Guid? tenant = null;
            if (response.StatusCode != HttpStatusCode.NotFound)
            {
                response.EnsureSuccessStatusCode();
                var site = await response.Content.ReadFromJsonAsync<Site>(cancellationToken: ct);
                if (site is null || site.TenantId == Guid.Empty || site.Subdomain != subdomain) throw new JsonException();
                tenant = site.TenantId;
            }
            var duration = tenant is null ? TimeSpan.FromSeconds(3) : ttl;
            cache.Set(subdomain, new Entry(tenant, time.GetUtcNow() + duration), new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = duration });
            return tenant;
        }
        finally { lookupGate.Release(); }
    }

    private static Task Problem(HttpContext context, int status, string code, string message) =>
        Results.Problem(statusCode: status, title: message, extensions: new Dictionary<string, object?> { ["code"] = code }).ExecuteAsync(context);

    public void Dispose() { cache.Dispose(); lookupGate.Dispose(); client.Dispose(); }
}
