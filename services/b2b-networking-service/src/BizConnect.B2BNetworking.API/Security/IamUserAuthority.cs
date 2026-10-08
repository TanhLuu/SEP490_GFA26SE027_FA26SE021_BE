using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;

namespace BizConnect.B2BNetworking.API.Security;

public sealed class IamUserAuthority(HttpClient http, IConfiguration config, IHttpContextAccessor? context = null)
{
    public async Task<IReadOnlyList<Claim>> ProjectAsync(string token, PathString path, CancellationToken ct)
    {
        try { return await ReadAsync(token, path, ct); }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { throw Unavailable(); }
    }
    private async Task<IReadOnlyList<Claim>> ReadAsync(string token, PathString path, CancellationToken ct)
    {
        var account = await new IamTokenValidator(config).AccountAsync(token, ct);
        using var profile = await GetAsync(token, "api/accounts/me", ct);
        if (profile is null || profile.RootElement.GetProperty("accountId").GetGuid() != account ||
            profile.RootElement.GetProperty("status").GetString() != "ACTIVE" ||
            !profile.RootElement.GetProperty("emailVerifiedAt").TryGetDateTimeOffset(out _))
            throw new RequestFailure(401, "UNAUTHORIZED");
        var claims = new List<Claim> { new("sub", account.ToString("D")) };
        using var company = await GetAsync(token, "api/accounts/me/company-access", ct);
        if (company is not null)
        {
            var root = company.RootElement;
            if (root.GetProperty("scopeType").GetString() != "COMPANY" ||
                !root.GetProperty("scopeId").TryGetGuid(out var id) || id == Guid.Empty ||
                !Project(root, claims, "COMPANY", id)) throw Unavailable();
            return claims;
        }
        var segments = path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var position = Array.IndexOf(segments, "tenants");
        if (position >= 0 && segments.Length > position + 1 && Guid.TryParse(segments[position + 1], out var tenant))
        {
            using var scope = await GetAsync(token, "api/accounts/me/permissions?scopeType=TENANT&scopeId=" + tenant.ToString("D"), ct);
            if (scope is not null) Project(scope.RootElement, claims, "TENANT", tenant);
        }
        return claims;
    }
    private static bool Project(JsonElement root, List<Claim> claims, string type, Guid id)
    {
        if (root.GetProperty("scopeType").GetString() != type || root.GetProperty("scopeId").GetGuid() != id) throw Unavailable();
        var roles = root.GetProperty("roles");
        if (roles.ValueKind != JsonValueKind.Array || roles.GetArrayLength() > 1) throw Unavailable();
        if (roles.GetArrayLength() == 0) return false;
        var role = roles[0]; var code = role.GetProperty("code").GetString(); var kind = role.GetProperty("type").GetString();
        var allowed = type == "COMPANY" ? kind == "SYSTEM" && code == "BUSINESS_OWNER" :
            kind == "CUSTOM" || kind == "SYSTEM" && code == "ASSOCIATION_ADMIN" && root.GetProperty("mfaVerified").GetBoolean();
        if (!allowed) return false;
        claims.Add(new("b2b.role", kind == "CUSTOM" ? "CUSTOM" : code!));
        claims.Add(new("b2b.scope", type));
        claims.Add(new(type == "COMPANY" ? "b2b.company" : "b2b.tenant", id.ToString("D")));
        foreach (var item in root.GetProperty("permissions").EnumerateArray())
        {
            var permission = item.GetString();
            if (string.IsNullOrWhiteSpace(permission) || permission.Length > 100) throw Unavailable();
            claims.Add(new("b2b.permission", permission));
        }
        return true;
    }
    private Uri Destination(string path)
    {
        var local = config["B2BUserAuthentication:AllowLocalHttp"] == "true" && config["ASPNETCORE_ENVIRONMENT"] == "Development";
        if (!Uri.TryCreate(config["B2BUserAuthentication:IamBaseUrl"], UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, config["B2BUserAuthentication:AllowedAuthority"], StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != "https" && !(local && uri.Scheme == "http" && (uri.IsLoopback || uri.Host == "iam-service")))) throw Unavailable();
        return new(uri, path);
    }
    private async Task<JsonDocument?> GetAsync(string token, string path, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Destination(path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Correlation-Id", context?.HttpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("D"));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized) throw new RequestFailure(401, "UNAUTHORIZED");
            if (response.StatusCode == HttpStatusCode.NoContent) return null;
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > 65536) throw Unavailable();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream(); var block = new byte[8192]; int read;
            while ((read = await stream.ReadAsync(block, ct)) > 0)
            {
                if (buffer.Length + read > 65536) throw Unavailable();
                buffer.Write(block, 0, read);
            }
            return JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { throw Unavailable(); }
    }
    private static RequestFailure Unavailable() => new(503, "IAM_DEPENDENCY_UNAVAILABLE");
}
