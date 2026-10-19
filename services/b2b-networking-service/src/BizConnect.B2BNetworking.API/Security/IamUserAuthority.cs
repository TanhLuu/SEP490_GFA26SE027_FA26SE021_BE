using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.Contracts.Iam.V1;
using Grpc.Core;
using Grpc.Net.Client;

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

        try
        {
            var iamUrl = config["B2BUserAuthentication:IamBaseUrl"];
            if (!string.IsNullOrWhiteSpace(iamUrl))
            {
                using var channel = GrpcChannel.ForAddress(iamUrl, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
                var iamClient = new IamAccountService.IamAccountServiceClient(channel);
                var headers = new Metadata { { "Authorization", $"Bearer {token}" } };

                var profile = await iamClient.GetAccountProfileAsync(new GetAccountProfileRequest(), headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                if (Guid.Parse(profile.AccountId) != account || profile.Status != "ACTIVE" ||
                    string.IsNullOrWhiteSpace(profile.EmailVerifiedAt) || !DateTimeOffset.TryParse(profile.EmailVerifiedAt, out _))
                    throw new RequestFailure(401, "UNAUTHORIZED");

                var claims = new List<Claim> { new("sub", account.ToString("D")) };
                if ((path.StartsWithSegments("/api/admin/measurement-units") || path.StartsWithSegments("/api/admin/business-post-policy")))
                {
                    var platform = await iamClient.GetEffectivePermissionsAsync(new GetEffectivePermissionsRequest { ScopeType = "PLATFORM" }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                    ProjectPlatform(platform.ScopeType, platform.ScopeId, platform.Roles.Select(x => (Code: (string?)x.Code, Kind: (string?)x.Type)).ToArray(), platform.MfaVerified, claims);
                    return claims;
                }

                try
                {
                    var company = await iamClient.GetCompanyAccessAsync(new GetCompanyAccessRequest(), headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                    if (!string.IsNullOrWhiteSpace(company.ScopeId))
                    {
                        var id = Guid.Parse(company.ScopeId);
                        if (company.ScopeType != "COMPANY" || id == Guid.Empty || !ProjectGrpc(company, claims, "COMPANY", id))
                            throw Unavailable();
                        return claims;
                    }
                }
                catch (RpcException ex) when (ex.StatusCode is StatusCode.NotFound or StatusCode.PermissionDenied) { }

                var segments = path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
                var position = Array.IndexOf(segments, "tenants");
                if (position >= 0 && segments.Length > position + 1 && Guid.TryParse(segments[position + 1], out var tenant))
                {
                    try
                    {
                        var scope = await iamClient.GetEffectivePermissionsAsync(new GetEffectivePermissionsRequest
                        {
                            ScopeType = "TENANT",
                            ScopeId = tenant.ToString("D")
                        }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                        ProjectGrpc(scope, claims, "TENANT", tenant);
                    }
                    catch (RpcException ex) when (ex.StatusCode is StatusCode.NotFound or StatusCode.PermissionDenied) { }
                }

                return claims;
            }
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            // Fallback to REST
        }
        catch (RpcException error) when (error.StatusCode == StatusCode.Unauthenticated) { throw new RequestFailure(401, "UNAUTHORIZED"); }
        catch (RpcException) { throw new RequestFailure(503, "GRPC_AUTHORITY_REJECTED"); }

        using var restProfile = await GetAsync(token, "api/accounts/me", ct);
        if (restProfile is null || restProfile.RootElement.GetProperty("accountId").GetGuid() != account ||
            restProfile.RootElement.GetProperty("status").GetString() != "ACTIVE" ||
            !restProfile.RootElement.GetProperty("emailVerifiedAt").TryGetDateTimeOffset(out _))
            throw new RequestFailure(401, "UNAUTHORIZED");
        var restClaims = new List<Claim> { new("sub", account.ToString("D")) };
        if ((path.StartsWithSegments("/api/admin/measurement-units") || path.StartsWithSegments("/api/admin/business-post-policy")))
        {
            using var platform = await GetAsync(token, "api/accounts/me/permissions?scopeType=PLATFORM", ct) ?? throw Unavailable();
            var root = platform.RootElement;
            var roles = root.GetProperty("roles");
            if (roles.ValueKind != JsonValueKind.Array) throw Unavailable();
            ProjectPlatform(root.GetProperty("scopeType").GetString(), root.GetProperty("scopeId").GetString(),
                roles.EnumerateArray().Select(x => (x.GetProperty("code").GetString(), x.GetProperty("type").GetString())).ToArray(), root.GetProperty("mfaVerified").GetBoolean(), restClaims);
            return restClaims;
        }
        using var restCompany = await GetAsync(token, "api/accounts/me/company-access", ct);
        if (restCompany is not null)
        {
            var root = restCompany.RootElement;
            if (root.GetProperty("scopeType").GetString() != "COMPANY" ||
                !root.GetProperty("scopeId").TryGetGuid(out var id) || id == Guid.Empty ||
                !Project(root, restClaims, "COMPANY", id)) throw Unavailable();
            return restClaims;
        }
        var restSegments = path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var restPosition = Array.IndexOf(restSegments, "tenants");
        if (restPosition >= 0 && restSegments.Length > restPosition + 1 && Guid.TryParse(restSegments[restPosition + 1], out var restTenant))
        {
            using var scope = await GetAsync(token, "api/accounts/me/permissions?scopeType=TENANT&scopeId=" + restTenant.ToString("D"), ct);
            if (scope is not null) Project(scope.RootElement, restClaims, "TENANT", restTenant);
        }
        return restClaims;
    }

    private static void ProjectPlatform(string? type, string? id, IReadOnlyList<(string? Code, string? Kind)> roles, bool mfa, List<Claim> claims)
    {
        if (type != "PLATFORM" || !string.IsNullOrEmpty(id) || roles.Count > 1) throw Unavailable();
        if (roles.Count != 1 || roles[0].Code != "SUPER_ADMIN" || roles[0].Kind != "SYSTEM" || !mfa) return;
        claims.Add(new("b2b.role", "SUPER_ADMIN")); claims.Add(new("b2b.scope", "PLATFORM"));
    }
    private static bool ProjectGrpc(CompanyAccessResponse root, List<Claim> claims, string type, Guid id)
    {
        if (root.ScopeType != type || Guid.Parse(root.ScopeId) != id) throw Unavailable();
        if (root.Roles.Count > 1) throw Unavailable();
        if (root.Roles.Count == 0) return false;
        var role = root.Roles[0]; var code = role.Code; var kind = role.Type;
        var allowed = kind == "SYSTEM" && code == "BUSINESS_OWNER";
        if (!allowed) return false;
        claims.Add(new("b2b.role", kind == "CUSTOM" ? "CUSTOM" : code!));
        claims.Add(new("b2b.scope", type));
        claims.Add(new("b2b.company", id.ToString("D")));
        foreach (var item in root.Permissions)
        {
            if (string.IsNullOrWhiteSpace(item) || item.Length > 100) throw Unavailable();
            claims.Add(new("b2b.permission", item));
        }
        return true;
    }

    private static bool ProjectGrpc(EffectivePermissionsResponse root, List<Claim> claims, string type, Guid id)
    {
        if (root.ScopeType != type || Guid.Parse(root.ScopeId) != id) throw Unavailable();
        if (root.Roles.Count > 1) throw Unavailable();
        if (root.Roles.Count == 0) return false;
        var role = root.Roles[0]; var code = role.Code; var kind = role.Type;
        var allowed = kind == "CUSTOM" || (kind == "SYSTEM" && code == "ASSOCIATION_ADMIN" && root.MfaVerified);
        if (!allowed) return false;
        claims.Add(new("b2b.role", kind == "CUSTOM" ? "CUSTOM" : code!));
        claims.Add(new("b2b.scope", type));
        claims.Add(new(type == "COMPANY" ? "b2b.company" : "b2b.tenant", id.ToString("D")));
        foreach (var item in root.Permissions)
        {
            if (string.IsNullOrWhiteSpace(item) || item.Length > 100) throw Unavailable();
            claims.Add(new("b2b.permission", item));
        }
        return true;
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
