using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.InsightsAudit.Domain;

namespace BizConnect.InsightsAudit.API.Security;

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
            throw new InsightsFailure(401, "UNAUTHORIZED");
        var claims = new List<Claim> { new("sub", account.ToString("D")) };
        var segments = path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var position = Array.IndexOf(segments, "tenants");
        if (position >= 0 && segments.Length > position + 1 && Guid.TryParse(segments[position + 1], out var tenant))
        {
            using var scope = await GetAsync(token, "api/accounts/me/permissions?scopeType=TENANT&scopeId=" + tenant.ToString("D"), ct);
            if (scope is not null) Project(scope.RootElement, claims, "TENANT", tenant);
        }
        else {
            using var scope=await GetAsync(token,"api/accounts/me/permissions?scopeType=PLATFORM",ct);
            if(scope is not null)Project(scope.RootElement,claims,"PLATFORM",null);
        }
        return claims;
    }
    private static bool Project(JsonElement root, List<Claim> claims, string type, Guid? id)
    {
        if (root.GetProperty("scopeType").GetString() != type || (root.GetProperty("scopeId").ValueKind==JsonValueKind.Null?null:(Guid?)root.GetProperty("scopeId").GetGuid()) != id) throw Unavailable();
        var roles = root.GetProperty("roles");
        if (roles.ValueKind != JsonValueKind.Array || roles.GetArrayLength() > 1) throw Unavailable();
        if (roles.GetArrayLength() == 0) return false;
        var role = roles[0]; var code = role.GetProperty("code").GetString(); var kind = role.GetProperty("type").GetString();
        var allowed=kind=="SYSTEM" && code=="SUPER_ADMIN" && root.GetProperty("mfaVerified").GetBoolean() ||
            type=="TENANT" && (kind=="CUSTOM" || kind=="SYSTEM" && code=="ASSOCIATION_ADMIN" && root.GetProperty("mfaVerified").GetBoolean());
        if(!allowed)return false;
        claims.Add(new("insights.role",kind=="CUSTOM"?"CUSTOM":code!));
        if(id is not null)claims.Add(new("insights.tenant",id.Value.ToString("D")));
        foreach (var item in root.GetProperty("permissions").EnumerateArray())
        {
            var permission = item.GetString();
            if (string.IsNullOrWhiteSpace(permission) || permission.Length > 100) throw Unavailable();
            claims.Add(new("insights.permission", permission));
        }
        return true;
    }
    private Uri Destination(string path)
    {
        var local = config["InsightsUserAuthentication:AllowLocalHttp"] == "true" && config["ASPNETCORE_ENVIRONMENT"] == "Development";
        if (!Uri.TryCreate(config["InsightsUserAuthentication:IamBaseUrl"], UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, config["InsightsUserAuthentication:AllowedAuthority"], StringComparison.OrdinalIgnoreCase) ||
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
            if (response.StatusCode == HttpStatusCode.Unauthorized) throw new InsightsFailure(401, "UNAUTHORIZED");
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
    private static InsightsFailure Unavailable() => new(503, "IAM_DEPENDENCY_UNAVAILABLE");
}
