using BizConnect.BillingPayment.Application.Common;
using BizConnect.Auth;
using BizConnect.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.Contracts.Iam.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace BizConnect.BillingPayment.Infrastructure.External;
// IAM access tokens contain account/session/security-stamp identifiers, NOT role or scope claims.
// A query selector chooses a context; only IAM's live response grants authority in that context.
// Never cache session/RBAC responses or accept role/identity headers as authorization evidence.
public sealed class IamBillingIdentityVerifier(HttpClient http, IConfiguration configuration, IHttpContextAccessor context) : IBillingIdentityVerifier
{
    private static readonly IamUserTokenValidationOptions TokenOptions = new()
    {
        Section = "BillingUserAuthentication",
        // This copy never enforced an upper bound on exp - iat; kept as it was.
        MaximumLifetime = null,
        Unconfigured = () => Unconfigured()
    };

    public async Task<BillingIdentity?> VerifyAsync(string bearer, CancellationToken ct)
    {
        var endpoint = configuration["BillingUserAuthentication:IamBaseUrl"];
        if (!TrustedEndpoint.TryResolve(endpoint, null, TrustedEndpointOptions.HttpsOnlyWithoutAuthority, out var baseUri))
            throw Unconfigured();
        if (await IamUserTokenValidator.ValidateAsync(bearer, configuration, TokenOptions, ct) is not { } accountId)
            return null;
        var query = context.HttpContext?.Request.Query;
        var scopeType = query?["iamScopeType"].ToString() ?? "";
        var scopeText = query?["iamScopeId"].ToString() ?? "";
        if (query?["iamScopeType"].Count > 1 || query?["iamScopeId"].Count > 1)
            return null;
        if (scopeType.Length == 0)
            scopeType = "PLATFORM";
        Guid? scopeId = null;
        if (scopeType == "PLATFORM")
        {
            if (scopeText.Length != 0)
                return null;
        }
        else if (scopeType is "TENANT" or "COMPANY" && Guid.TryParse(scopeText, out var selected) && selected != Guid.Empty)
            scopeId = selected;
        else
            return null;
        try
        {
            using var channel = GrpcChannel.ForAddress(baseUri, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var iamClient = new IamAccountService.IamAccountServiceClient(channel);
            var headers = new Metadata
            {
                {
                    "Authorization",
                    $"Bearer {bearer}"}
            };
            var profile = await iamClient.GetAccountProfileAsync(new GetAccountProfileRequest(), headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            if (Guid.Parse(profile.AccountId) != accountId || profile.Status != "ACTIVE" || string.IsNullOrWhiteSpace(profile.EmailVerifiedAt) || !DateTimeOffset.TryParse(profile.EmailVerifiedAt, out _))
                return null;
            var permReq = new GetEffectivePermissionsRequest
            {
                ScopeType = scopeType
            };
            if (scopeId is not null)
                permReq.ScopeId = scopeId.Value.ToString("D");
            var permissions = await iamClient.GetEffectivePermissionsAsync(permReq, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            if (permissions.ScopeType != scopeType || (scopeId is null ? !string.IsNullOrWhiteSpace(permissions.ScopeId) : Guid.Parse(permissions.ScopeId) != scopeId))
                throw Dependency();
            if (permissions.Roles.Count > 1)
                throw Dependency();
            if (permissions.Roles.Count == 0)
                return new(accountId, "", "", scopeType, scopeId);
            var role = permissions.Roles[0];
            var code = role.Code;
            var kind = role.Type;
            if (string.IsNullOrWhiteSpace(code) || code.Length > 100 || kind is not ("SYSTEM" or "CUSTOM"))
                throw Dependency();
            return new(accountId, code, kind, scopeType, scopeId, permissions.Permissions.ToHashSet(StringComparer.Ordinal));
        }
        catch (RpcException error)when (error.StatusCode is StatusCode.Unauthenticated or StatusCode.PermissionDenied)
        {
            return null;
        }
        catch (RpcException)
        {
            throw Dependency();
        }
    }

    private static BillingException Unconfigured() => new(503, "TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED");
    private static BillingException Dependency() => new(503, "IAM_DEPENDENCY_UNAVAILABLE");
}
