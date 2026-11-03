using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using Microsoft.Extensions.Options;

namespace BizConnect.PlatformTenant.API.Authentication;
// Request-only live authority; never store or cache IAM profiles, sessions or RBAC responses.
public sealed class IamUserClient(HttpClient http, IHttpContextAccessor accessor, IOptions<JwtOptions> options)
{
    public async Task<bool> ProjectAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        try
        {
            using var profile = await GetAsync("api/accounts/me", ct);
            if (profile is null)
                return false;
            var root = profile.RootElement;
            if (!Guid.TryParse(principal.FindFirst("sub")?.Value, out var account) || root.GetProperty("accountId").GetGuid() != account || root.GetProperty("status").GetString() != "ACTIVE" || root.GetProperty("emailVerifiedAt").ValueKind != JsonValueKind.String || !root.GetProperty("emailVerifiedAt").TryGetDateTimeOffset(out _))
                return false;
            using var global = await GetAsync("api/accounts/me/permissions?scopeType=PLATFORM", ct);
            if (global is null)
                return false;
            var identity = (ClaimsIdentity)principal.Identity!;
            if (Project(global.RootElement, "PLATFORM", null, identity, onlySuperAdmin: true))
                return true;
            // The path is only a selector; IAM must confirm the exact tenant.
            var path = accessor.HttpContext!.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
            var position = Array.IndexOf(path, "tenants");
            if (position >= 0 && path.Length > position + 1 && Guid.TryParse(path[position + 1], out var tenant))
            {
                using var scoped = await GetAsync("api/accounts/me/permissions?scopeType=TENANT&scopeId=" + tenant.ToString("D"), ct);
                if (scoped is not null)
                    Project(scoped.RootElement, "TENANT", tenant, identity, false);
            }

            var companyAt = Array.IndexOf(path, "companies");
            if (companyAt >= 0 && path.Length > companyAt + 1 && Guid.TryParse(path[companyAt + 1], out var company))
            {
                using var scoped = await GetAsync("api/accounts/me/permissions?scopeType=COMPANY&scopeId=" + company.ToString("D"), ct);
                if (scoped is not null)
                    Project(scoped.RootElement, "COMPANY", company, identity, false);
            }

            return true;
        }
        catch (Exception error)when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new ServiceUnavailableException("IAM authorization response is invalid.");
        }
    }

    private bool Project(JsonElement root, string scope, Guid? tenant, ClaimsIdentity identity, bool onlySuperAdmin)
    {
        if (root.GetProperty("scopeType").GetString() != scope || (tenant is null ? root.GetProperty("scopeId").ValueKind != JsonValueKind.Null : root.GetProperty("scopeId").GetGuid() != tenant))
            throw new ServiceUnavailableException("IAM returned an inconsistent scope.");
        var roles = root.GetProperty("roles");
        if (roles.ValueKind != JsonValueKind.Array || roles.GetArrayLength() > 1)
            throw new ServiceUnavailableException("IAM role response is invalid.");
        if (roles.GetArrayLength() == 0)
            return false;
        var role = roles[0];
        var code = role.GetProperty("code").GetString();
        var kind = role.GetProperty("type").GetString();
        var superAdmin = code == "SUPER_ADMIN" && kind == "SYSTEM" && scope == "PLATFORM";
        if (onlySuperAdmin && !superAdmin)
            return false;
        if (kind is not ("SYSTEM" or "CUSTOM") || string.IsNullOrWhiteSpace(code) || code.Length > 100 || ((superAdmin || code == "ASSOCIATION_ADMIN") && !root.GetProperty("mfaVerified").GetBoolean()))
            return false;
        if (kind == "SYSTEM" && (superAdmin || code == "ASSOCIATION_ADMIN" && scope == "TENANT" || code == "BUSINESS_OWNER" && scope == "COMPANY"))
            identity.AddClaim(new(options.Value.RoleClaim, code));
        if (tenant is not null)
            identity.AddClaim(new(scope == "COMPANY" ? options.Value.CompanyIdClaim : options.Value.TenantIdClaim, tenant.Value.ToString("D")));
        foreach (var permission in root.GetProperty("permissions").EnumerateArray())
        {
            var value = permission.GetString();
            if (!string.IsNullOrWhiteSpace(value) && value.Length <= 100)
                identity.AddClaim(new(options.Value.PermissionClaim, value));
        }

        return superAdmin;
    }

    private async Task<JsonDocument?> GetAsync(string path, CancellationToken ct)
    {
        var bearer = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!AuthenticationHeaderValue.TryParse(bearer, out var auth) || auth.Scheme != "Bearer" || string.IsNullOrWhiteSpace(auth.Parameter))
            return null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(options.Value.IamBaseUrl), path));
            request.Headers.Authorization = auth;
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return null;
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > 65536)
                throw new ServiceUnavailableException("IAM dependency unavailable.");
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var block = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(block, ct)) > 0)
            {
                if (buffer.Length + read > 65536)
                    throw new ServiceUnavailableException("IAM response exceeds limit.");
                buffer.Write(block, 0, read);
            }

            return JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new ServiceUnavailableException("IAM dependency unavailable.");
        }
        catch (Exception error)when (error is HttpRequestException or JsonException)
        {
            throw new ServiceUnavailableException("IAM dependency unavailable.");
        }
    }
}
