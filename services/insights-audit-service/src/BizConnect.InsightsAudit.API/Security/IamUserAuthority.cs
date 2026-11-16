using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.Contracts.Iam.V1;
using BizConnect.InsightsAudit.Domain.Rules;
using Grpc.Core;
using Grpc.Net.Client;

namespace BizConnect.InsightsAudit.API.Security;

public sealed class IamUserAuthority(HttpClient http, IConfiguration config)
{
    public async Task<IReadOnlyList<Claim>> ProjectAsync(string token, PathString path, CancellationToken ct)
    {
        try { return await ReadAsync(token, path, ct); }
        catch (InsightsFailure) { throw; }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { throw Unavailable(); }
    }
    private async Task<IReadOnlyList<Claim>> ReadAsync(string token, PathString path, CancellationToken ct)
    {
        var account = await new IamTokenValidator(config).AccountAsync(token, ct);

        try
        {
            using var channel = GrpcChannel.ForAddress(Destination(""), new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var iamClient = new IamAccountService.IamAccountServiceClient(channel);
            var headers = new Metadata { { "Authorization", $"Bearer {token}" } };

            var profile = await iamClient.GetAccountProfileAsync(new GetAccountProfileRequest(), headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            if (Guid.Parse(profile.AccountId) != account || profile.Status != "ACTIVE" ||
                string.IsNullOrWhiteSpace(profile.EmailVerifiedAt) || !DateTimeOffset.TryParse(profile.EmailVerifiedAt, out _))
                throw new InsightsFailure(InsightsFailureKind.Unauthenticated, "UNAUTHORIZED");

            var claims = new List<Claim> { new("sub", account.ToString("D")) };
            var segments = path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
            var position = Array.IndexOf(segments, "tenants");
            if (position >= 0 && segments.Length > position + 1 && Guid.TryParse(segments[position + 1], out var tenant))
            {
                var scope = await iamClient.GetEffectivePermissionsAsync(new GetEffectivePermissionsRequest
                {
                    ScopeType = "TENANT",
                    ScopeId = tenant.ToString("D")
                }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                ProjectGrpc(scope, claims, "TENANT", tenant);
            }
            else
            {
                var scope = await iamClient.GetEffectivePermissionsAsync(new GetEffectivePermissionsRequest
                {
                    ScopeType = "PLATFORM",
                    ScopeId = ""
                }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                ProjectGrpc(scope, claims, "PLATFORM", null);
            }
            return claims;
        }
        catch (InsightsFailure)
        {
            throw;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unauthenticated)
        {
            throw new InsightsFailure(InsightsFailureKind.Unauthenticated, "UNAUTHORIZED");
        }
        catch (RpcException error) { throw new InsightsFailure(error.StatusCode == StatusCode.Unauthenticated ? InsightsFailureKind.Unauthenticated : error.StatusCode == StatusCode.PermissionDenied ? InsightsFailureKind.Forbidden : InsightsFailureKind.Unavailable, "GRPC_AUTHORITY_REJECTED"); }
    }
    private static bool ProjectGrpc(EffectivePermissionsResponse root, List<Claim> claims, string type, Guid? id)
    {
        var rootId = string.IsNullOrWhiteSpace(root.ScopeId) ? (Guid?)null : Guid.Parse(root.ScopeId);
        if (root.ScopeType != type || rootId != id) throw Unavailable();
        if (root.Roles.Count > 1) throw Unavailable();
        if (root.Roles.Count == 0) return false;
        var role = root.Roles[0]; var code = role.Code; var kind = role.Type;
        var allowed = kind == "SYSTEM" && code == "SUPER_ADMIN" && root.MfaVerified ||
            type == "TENANT" && (kind == "CUSTOM" || (kind == "SYSTEM" && code == "ASSOCIATION_ADMIN" && root.MfaVerified));
        if (!allowed) return false;
        claims.Add(new("insights.role", kind == "CUSTOM" ? "CUSTOM" : code!));
        if (id is not null) claims.Add(new("insights.tenant", id.Value.ToString("D")));
        foreach (var item in root.Permissions)
        {
            if (string.IsNullOrWhiteSpace(item) || item.Length > 100) throw Unavailable();
            claims.Add(new("insights.permission", item));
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
    private static InsightsFailure Unavailable() => new(InsightsFailureKind.Unavailable, "IAM_DEPENDENCY_UNAVAILABLE");
}
