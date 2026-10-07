using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;

using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using Microsoft.Extensions.Options;

namespace BizConnect.CommunityEvent.API.Integration;

// Request-only live authority; never store or cache IAM profiles, sessions or RBAC responses.
public sealed class IamUserClient(HttpClient http, IHttpContextAccessor accessor, IOptions<JwtOptions> options)
{
    public async Task<bool> ProjectAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        try
        {
            using var profile = await GetAsync("api/accounts/me", ct);
            if (profile is null) return false;
            var root = profile.RootElement;
            if (!Guid.TryParse(principal.FindFirst("sub")?.Value, out var account)
                || root.GetProperty("accountId").GetGuid() != account || root.GetProperty("status").GetString() != "ACTIVE"
                || root.GetProperty("emailVerifiedAt").ValueKind != JsonValueKind.String
                || !root.GetProperty("emailVerifiedAt").TryGetDateTimeOffset(out _)) return false;
            var identity = (ClaimsIdentity)principal.Identity!;
            var path = accessor.HttpContext!.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
            var position = Array.IndexOf(path, "tenants");
            Guid? tenant = position >= 0 && path.Length > position + 1 && Guid.TryParse(path[position + 1], out var id) && id != Guid.Empty ? id : null;
            if (tenant is not null)
            {
                using var scoped = await GetAsync("api/accounts/me/permissions?scopeType=TENANT&scopeId=" + tenant.Value.ToString("D"), ct);
                if (scoped is not null && Project(scoped.RootElement, "TENANT", tenant, identity, false)) return true;
            }
            using var company = await GetAsync("api/accounts/me/company-access", ct);
            if (company is not null)
            {
                var companyId = company.RootElement.GetProperty("scopeId").GetGuid();
                if (companyId == Guid.Empty) throw new ExternalDependencyUnavailableException();
                if (Project(company.RootElement, "COMPANY", companyId, identity, false))
                {
                    // A path selector is NOT membership evidence; Company adapter separately verifies eligibility.
                    if (tenant is not null) identity.AddClaim(new(options.Value.TenantIdClaim, tenant.Value.ToString("D")));
                    return true;
                }
            }
            using var global = await GetAsync("api/accounts/me/permissions?scopeType=PLATFORM", ct);
            if (global is not null) Project(global.RootElement, "PLATFORM", null, identity, true);
            return true;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        { throw new ExternalDependencyUnavailableException(); }
    }
    private bool Project(JsonElement root, string scope, Guid? tenant, ClaimsIdentity identity, bool onlySuperAdmin)
    {
        if (root.GetProperty("scopeType").GetString() != scope
            || (tenant is null ? root.GetProperty("scopeId").ValueKind != JsonValueKind.Null : root.GetProperty("scopeId").GetGuid() != tenant))
            throw new ExternalDependencyUnavailableException();
        var roles = root.GetProperty("roles");
        if (roles.ValueKind != JsonValueKind.Array || roles.GetArrayLength() > 1) throw new ExternalDependencyUnavailableException();
        if (roles.GetArrayLength() == 0) return false;
        var role = roles[0]; var code = role.GetProperty("code").GetString(); var kind = role.GetProperty("type").GetString();
        var superAdmin = code == "SUPER_ADMIN" && kind == "SYSTEM" && scope == "PLATFORM";
        if (onlySuperAdmin && !superAdmin) return false;
        if (kind is not ("SYSTEM" or "CUSTOM") || string.IsNullOrWhiteSpace(code) || code.Length > 100
            || ((superAdmin || code == "ASSOCIATION_ADMIN") && !root.GetProperty("mfaVerified").GetBoolean())) return false;
        if (!(kind == "CUSTOM" && scope == "TENANT" || kind == "SYSTEM" && (superAdmin
            || code == "ASSOCIATION_ADMIN" && scope == "TENANT" || code == "BUSINESS_OWNER" && scope == "COMPANY"))) return false;
        var permissions = root.GetProperty("permissions");
        if (permissions.ValueKind != JsonValueKind.Array || permissions.GetArrayLength() > 512) throw new ExternalDependencyUnavailableException();
        var liveCodes = permissions.EnumerateArray().Select(x => x.GetString()).ToArray();
        if (liveCodes.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 100)) throw new ExternalDependencyUnavailableException();
        if (code == "ASSOCIATION_ADMIN" && !CommunityPermissions.AdminBaseline.All(x => liveCodes.Contains(x))) return false;
        identity.AddClaim(new(options.Value.RoleClaim, kind == "CUSTOM" ? "CUSTOM" : code));
        identity.AddClaim(new("scope_type", scope));
        if (scope == "TENANT") identity.AddClaim(new(options.Value.TenantIdClaim, tenant!.Value.ToString("D")));
        if (scope == "COMPANY") identity.AddClaim(new("company_id", tenant!.Value.ToString("D")));
        foreach (var permission in root.GetProperty("permissions").EnumerateArray())
        {
            var value = permission.GetString();
            if (!string.IsNullOrWhiteSpace(value) && value.Length <= 100) identity.AddClaim(new(options.Value.PermissionClaim, value));
        }
        return true;
    }
    private async Task<JsonDocument?> GetAsync(string path, CancellationToken ct)
    {
        var bearer = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!AuthenticationHeaderValue.TryParse(bearer, out var auth) || auth.Scheme != "Bearer" || string.IsNullOrWhiteSpace(auth.Parameter)) return null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(options.Value.IamBaseUrl), path));
            request.Headers.Authorization = auth;
            request.Headers.Add("X-Correlation-Id", CommunityHttp.Correlation(accessor));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized) throw new UnauthenticatedException();
            if (response.StatusCode == HttpStatusCode.Forbidden) throw new ForbiddenException();
            if (response.StatusCode == HttpStatusCode.NoContent && path == "api/accounts/me/company-access") return null;
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > 65536 || response.Content.Headers.ContentType?.MediaType != "application/json")
                throw new ExternalDependencyUnavailableException();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var block = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(block, ct)) > 0)
            {
                if (buffer.Length + read > 65536) throw new ExternalDependencyUnavailableException();
                buffer.Write(block, 0, read);
            }
            return JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new ExternalDependencyUnavailableException(); }
        catch (Exception error) when (error is HttpRequestException or JsonException) { throw new ExternalDependencyUnavailableException(); }
    }
}
