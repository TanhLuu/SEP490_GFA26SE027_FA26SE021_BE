using BizConnect.PlatformTenant.Application.Common;

using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;

using Microsoft.Extensions.Options;

namespace BizConnect.PlatformTenant.API.Authentication;
// Request-only live authority; never store or cache IAM profiles, sessions or RBAC responses.
public sealed class IamUserClient(HttpClient http, IHttpContextAccessor accessor, IOptions<JwtOptions> options)
{
    public async Task<bool> ProjectAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var bearer = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!AuthenticationHeaderValue.TryParse(bearer, out var auth) || auth.Scheme != "Bearer" || string.IsNullOrWhiteSpace(auth.Parameter))
            return false;
        // The path is only a selector; IAM must confirm the exact tenant.
        var path = accessor.HttpContext!.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        // The availability read is open to everyone, but only the association's own people get the reason it is suspended.
        var tenant = Selector(path, "tenants") ?? (path is [.., "availability"] ? Selector(path, "associations") : null);
        var company = Selector(path, "companies");
        // The reads are independent, so they run together; they are still applied in order, and a read that is no longer
        // needed (the profile is not active, or the caller is a Super Admin) is cancelled and its answer discarded.
        using var speculative = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var profileRead = GetAsync(auth, "api/accounts/me", ct);
        var globalRead = GetAsync(auth, "api/accounts/me/permissions?scopeType=PLATFORM", speculative.Token);
        var tenantRead = tenant is { } t ? GetAsync(auth, "api/accounts/me/permissions?scopeType=TENANT&scopeId=" + t.ToString("D"), speculative.Token) : null;
        var companyRead = company is { } c ? GetAsync(auth, "api/accounts/me/permissions?scopeType=COMPANY&scopeId=" + c.ToString("D"), speculative.Token) : null;
        try
        {
            using var profile = await profileRead;
            if (profile is null)
                return false;
            var root = profile.RootElement;
            if (!Guid.TryParse(principal.FindFirst("sub")?.Value, out var account) || root.GetProperty("accountId").GetGuid() != account || root.GetProperty("status").GetString() != "ACTIVE" || root.GetProperty("emailVerifiedAt").ValueKind != JsonValueKind.String || !root.GetProperty("emailVerifiedAt").TryGetDateTimeOffset(out _))
                return false;
            using var global = await globalRead;
            if (global is null)
                return false;
            var identity = (ClaimsIdentity)principal.Identity!;
            if (Project(global.RootElement, "PLATFORM", null, identity, onlySuperAdmin: true))
                return true;
            if (tenantRead is not null)
            {
                using var scoped = await tenantRead;
                if (scoped is not null)
                    Project(scoped.RootElement, "TENANT", tenant, identity, false);
            }

            if (companyRead is not null)
            {
                using var scoped = await companyRead;
                if (scoped is not null)
                    Project(scoped.RootElement, "COMPANY", company, identity, false);
            }

            return true;
        }
        catch (Exception error)when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new ServiceUnavailableException("IAM authorization response is invalid.");
        }
        finally
        {
            speculative.Cancel();
            foreach (var read in new[] { globalRead, tenantRead, companyRead })
                if (read is not null)
                    try { (await read)?.Dispose(); } catch { } // already applied, failed or no longer needed
        }
    }

    private static Guid? Selector(string[] path, string segment)
    {
        var at = Array.IndexOf(path, segment);
        return at >= 0 && path.Length > at + 1 && Guid.TryParse(path[at + 1], out var id) ? id : null;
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

    private async Task<JsonDocument?> GetAsync(AuthenticationHeaderValue auth, string path, CancellationToken ct)
    {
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
