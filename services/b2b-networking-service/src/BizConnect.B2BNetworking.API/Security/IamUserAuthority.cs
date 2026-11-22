using BizConnect.B2BNetworking.Application.Common;
using System.Security.Claims;
using BizConnect.Contracts.Iam.V1;
using Grpc.Core;
using Grpc.Net.Client;

namespace BizConnect.B2BNetworking.API.Security;

public sealed class IamUserAuthority(HttpClient http, IConfiguration config)
{
    public async Task<IReadOnlyList<Claim>> ProjectAsync(string token, PathString path, CancellationToken ct)
    {
        try { return await ReadAsync(token, path, ct); }
        catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException or FormatException) { throw Unavailable(); }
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
                if (path.StartsWithSegments("/api/admin/measurement-units") || path.StartsWithSegments("/api/admin/product-categories"))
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
        catch (RpcException error) when (error.StatusCode == StatusCode.Unauthenticated) { throw new RequestFailure(401, "UNAUTHORIZED"); }
        catch (RpcException) { throw new RequestFailure(503, "GRPC_AUTHORITY_REJECTED"); }

        throw Unavailable();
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

    private static RequestFailure Unavailable() => new(503, "IAM_DEPENDENCY_UNAVAILABLE");
}
