using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.Contracts.Iam.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Options;

namespace BizConnect.CommunityEvent.Infrastructure.External;
// Request-only live authority; never store or cache IAM profiles, sessions or RBAC responses.
public sealed class IamUserClient(HttpClient http, IHttpContextAccessor accessor, IOptions<JwtOptions> options)
{
    public async Task<bool> ProjectAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var bearer = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (AuthenticationHeaderValue.TryParse(bearer, out var auth) && auth.Scheme == "Bearer" && !string.IsNullOrWhiteSpace(auth.Parameter))
        {
            try
            {
                using var channel = GrpcChannel.ForAddress(options.Value.IamBaseUrl, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
                var iamClient = new IamAccountService.IamAccountServiceClient(channel);
                var headers = new Metadata
                {
                    {
                        "Authorization",
                        $"Bearer {auth.Parameter}"}
                };
                var profile = await iamClient.GetAccountProfileAsync(new GetAccountProfileRequest(), headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                if (!Guid.TryParse(principal.FindFirst("sub")?.Value, out var account) || Guid.Parse(profile.AccountId) != account || profile.Status != "ACTIVE" || string.IsNullOrWhiteSpace(profile.EmailVerifiedAt) || !DateTimeOffset.TryParse(profile.EmailVerifiedAt, out _))
                    return false;
                var identity = (ClaimsIdentity)principal.Identity!;
                var path = accessor.HttpContext!.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
                var position = Array.IndexOf(path, "tenants");
                Guid? tenant = position >= 0 && path.Length > position + 1 && Guid.TryParse(path[position + 1], out var id) && id != Guid.Empty ? id : null;
                if (tenant is not null)
                {
                    try
                    {
                        var scoped = await iamClient.GetEffectivePermissionsAsync(new GetEffectivePermissionsRequest { ScopeType = "TENANT", ScopeId = tenant.Value.ToString("D") }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                        if (ProjectGrpc(scoped, "TENANT", tenant, identity, false))
                            return true;
                    }
                    catch (RpcException ex)when (ex.StatusCode is StatusCode.NotFound or StatusCode.PermissionDenied)
                    {
                    }
                }

                try
                {
                    var company = await iamClient.GetCompanyAccessAsync(new GetCompanyAccessRequest(), headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                    if (!string.IsNullOrWhiteSpace(company.ScopeId))
                    {
                        var companyId = Guid.Parse(company.ScopeId);
                        if (companyId == Guid.Empty)
                            throw new ExternalDependencyUnavailableException();
                        if (ProjectGrpc(company, "COMPANY", companyId, identity, false))
                        {
                            if (tenant is not null)
                                identity.AddClaim(new(options.Value.TenantIdClaim, tenant.Value.ToString("D")));
                            return true;
                        }
                    }
                }
                catch (RpcException ex)when (ex.StatusCode is StatusCode.NotFound or StatusCode.PermissionDenied)
                {
                }

                try
                {
                    var global = await iamClient.GetEffectivePermissionsAsync(new GetEffectivePermissionsRequest { ScopeType = "PLATFORM" }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                    ProjectGrpc(global, "PLATFORM", null, identity, true);
                }
                catch (RpcException ex)when (ex.StatusCode is StatusCode.NotFound or StatusCode.PermissionDenied)
                {
                }

                return true;
            }
            catch (RpcException transportError)when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
            {
            // Fallback to REST
            }
            catch (RpcException error)when (error.StatusCode == StatusCode.Unauthenticated)
            {
                return false;
            }
            catch (RpcException)
            {
                throw new ExternalDependencyUnavailableException();
            }
        }

        try
        {
            using var profile = await GetAsync("api/accounts/me", ct);
            if (profile is null)
                return false;
            var root = profile.RootElement;
            if (!Guid.TryParse(principal.FindFirst("sub")?.Value, out var account) || root.GetProperty("accountId").GetGuid() != account || root.GetProperty("status").GetString() != "ACTIVE" || root.GetProperty("emailVerifiedAt").ValueKind != JsonValueKind.String || !root.GetProperty("emailVerifiedAt").TryGetDateTimeOffset(out _))
                return false;
            var identity = (ClaimsIdentity)principal.Identity!;
            var path = accessor.HttpContext!.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
            var position = Array.IndexOf(path, "tenants");
            Guid? tenant = position >= 0 && path.Length > position + 1 && Guid.TryParse(path[position + 1], out var id) && id != Guid.Empty ? id : null;
            if (tenant is not null)
            {
                using var scoped = await GetAsync("api/accounts/me/permissions?scopeType=TENANT&scopeId=" + tenant.Value.ToString("D"), ct);
                if (scoped is not null && Project(scoped.RootElement, "TENANT", tenant, identity, false))
                    return true;
            }

            using var company = await GetAsync("api/accounts/me/company-access", ct);
            if (company is not null)
            {
                var companyId = company.RootElement.GetProperty("scopeId").GetGuid();
                if (companyId == Guid.Empty)
                    throw new ExternalDependencyUnavailableException();
                if (Project(company.RootElement, "COMPANY", companyId, identity, false))
                {
                    // A path selector is NOT membership evidence; Company adapter separately verifies eligibility.
                    if (tenant is not null)
                        identity.AddClaim(new(options.Value.TenantIdClaim, tenant.Value.ToString("D")));
                    return true;
                }
            }

            using var global = await GetAsync("api/accounts/me/permissions?scopeType=PLATFORM", ct);
            if (global is not null)
                Project(global.RootElement, "PLATFORM", null, identity, true);
            return true;
        }
        catch (Exception error)when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    private bool ProjectGrpc(EffectivePermissionsResponse root, string scope, Guid? tenant, ClaimsIdentity identity, bool onlySuperAdmin)
    {
        if (root.ScopeType != scope || (tenant is null ? !string.IsNullOrWhiteSpace(root.ScopeId) : Guid.Parse(root.ScopeId) != tenant))
            throw new ExternalDependencyUnavailableException();
        if (root.Roles.Count > 1)
            throw new ExternalDependencyUnavailableException();
        if (root.Roles.Count == 0)
            return false;
        var role = root.Roles[0];
        var code = role.Code;
        var kind = role.Type;
        var superAdmin = code == "SUPER_ADMIN" && kind == "SYSTEM" && scope == "PLATFORM";
        if (onlySuperAdmin && !superAdmin)
            return false;
        if (kind is not ("SYSTEM" or "CUSTOM") || string.IsNullOrWhiteSpace(code) || code.Length > 100 || ((superAdmin || code == "ASSOCIATION_ADMIN") && !root.MfaVerified))
            return false;
        if (!(kind == "CUSTOM" && scope == "TENANT" || kind == "SYSTEM" && (superAdmin || code == "ASSOCIATION_ADMIN" && scope == "TENANT" || code == "BUSINESS_OWNER" && scope == "COMPANY")))
            return false;
        var liveCodes = root.Permissions.ToArray();
        if (liveCodes.Length > 512 || liveCodes.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 100))
            throw new ExternalDependencyUnavailableException();
        if (code == "ASSOCIATION_ADMIN" && !CommunityPermissions.AdminBaseline.All(x => liveCodes.Contains(x)))
            return false;
        identity.AddClaim(new(options.Value.RoleClaim, kind == "CUSTOM" ? "CUSTOM" : code));
        identity.AddClaim(new("scope_type", scope));
        if (scope == "TENANT")
            identity.AddClaim(new(options.Value.TenantIdClaim, tenant!.Value.ToString("D")));
        if (scope == "COMPANY")
            identity.AddClaim(new("company_id", tenant!.Value.ToString("D")));
        foreach (var value in root.Permissions)
        {
            if (!string.IsNullOrWhiteSpace(value) && value.Length <= 100)
                identity.AddClaim(new(options.Value.PermissionClaim, value));
        }

        return true;
    }

    private bool ProjectGrpc(CompanyAccessResponse root, string scope, Guid? tenant, ClaimsIdentity identity, bool onlySuperAdmin)
    {
        if (root.ScopeType != scope || (tenant is null ? !string.IsNullOrWhiteSpace(root.ScopeId) : Guid.Parse(root.ScopeId) != tenant))
            throw new ExternalDependencyUnavailableException();
        if (root.Roles.Count > 1)
            throw new ExternalDependencyUnavailableException();
        if (root.Roles.Count == 0)
            return false;
        var role = root.Roles[0];
        var code = role.Code;
        var kind = role.Type;
        var superAdmin = code == "SUPER_ADMIN" && kind == "SYSTEM" && scope == "PLATFORM";
        if (onlySuperAdmin && !superAdmin)
            return false;
        if (kind is not ("SYSTEM" or "CUSTOM") || string.IsNullOrWhiteSpace(code) || code.Length > 100 || ((superAdmin || code == "ASSOCIATION_ADMIN") && !root.MfaVerified))
            return false;
        if (!(kind == "CUSTOM" && scope == "TENANT" || kind == "SYSTEM" && (superAdmin || code == "ASSOCIATION_ADMIN" && scope == "TENANT" || code == "BUSINESS_OWNER" && scope == "COMPANY")))
            return false;
        var liveCodes = root.Permissions.ToArray();
        if (liveCodes.Length > 512 || liveCodes.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 100))
            throw new ExternalDependencyUnavailableException();
        if (code == "ASSOCIATION_ADMIN" && !CommunityPermissions.AdminBaseline.All(x => liveCodes.Contains(x)))
            return false;
        identity.AddClaim(new(options.Value.RoleClaim, kind == "CUSTOM" ? "CUSTOM" : code));
        identity.AddClaim(new("scope_type", scope));
        if (scope == "TENANT")
            identity.AddClaim(new(options.Value.TenantIdClaim, tenant!.Value.ToString("D")));
        if (scope == "COMPANY")
            identity.AddClaim(new("company_id", tenant!.Value.ToString("D")));
        foreach (var value in root.Permissions)
        {
            if (!string.IsNullOrWhiteSpace(value) && value.Length <= 100)
                identity.AddClaim(new(options.Value.PermissionClaim, value));
        }

        return true;
    }

    private bool Project(JsonElement root, string scope, Guid? tenant, ClaimsIdentity identity, bool onlySuperAdmin)
    {
        if (root.GetProperty("scopeType").GetString() != scope || (tenant is null ? root.GetProperty("scopeId").ValueKind != JsonValueKind.Null : root.GetProperty("scopeId").GetGuid() != tenant))
            throw new ExternalDependencyUnavailableException();
        var roles = root.GetProperty("roles");
        if (roles.ValueKind != JsonValueKind.Array || roles.GetArrayLength() > 1)
            throw new ExternalDependencyUnavailableException();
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
        if (!(kind == "CUSTOM" && scope == "TENANT" || kind == "SYSTEM" && (superAdmin || code == "ASSOCIATION_ADMIN" && scope == "TENANT" || code == "BUSINESS_OWNER" && scope == "COMPANY")))
            return false;
        var permissions = root.GetProperty("permissions");
        if (permissions.ValueKind != JsonValueKind.Array || permissions.GetArrayLength() > 512)
            throw new ExternalDependencyUnavailableException();
        var liveCodes = permissions.EnumerateArray().Select(x => x.GetString()).ToArray();
        if (liveCodes.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 100))
            throw new ExternalDependencyUnavailableException();
        if (code == "ASSOCIATION_ADMIN" && !CommunityPermissions.AdminBaseline.All(x => liveCodes.Contains(x)))
            return false;
        identity.AddClaim(new(options.Value.RoleClaim, kind == "CUSTOM" ? "CUSTOM" : code));
        identity.AddClaim(new("scope_type", scope));
        if (scope == "TENANT")
            identity.AddClaim(new(options.Value.TenantIdClaim, tenant!.Value.ToString("D")));
        if (scope == "COMPANY")
            identity.AddClaim(new("company_id", tenant!.Value.ToString("D")));
        foreach (var permission in root.GetProperty("permissions").EnumerateArray())
        {
            var value = permission.GetString();
            if (!string.IsNullOrWhiteSpace(value) && value.Length <= 100)
                identity.AddClaim(new(options.Value.PermissionClaim, value));
        }

        return true;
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
            request.Headers.Add("X-Correlation-Id", CommunityHttp.Correlation(accessor));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new UnauthenticatedException();
            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new ForbiddenException();
            if (response.StatusCode == HttpStatusCode.NoContent && path == "api/accounts/me/company-access")
                return null;
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > 65536 || response.Content.Headers.ContentType?.MediaType != "application/json")
                throw new ExternalDependencyUnavailableException();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var block = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(block, ct)) > 0)
            {
                if (buffer.Length + read > 65536)
                    throw new ExternalDependencyUnavailableException();
                buffer.Write(block, 0, read);
            }

            return JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new ExternalDependencyUnavailableException();
        }
        catch (Exception error)when (error is HttpRequestException or JsonException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
