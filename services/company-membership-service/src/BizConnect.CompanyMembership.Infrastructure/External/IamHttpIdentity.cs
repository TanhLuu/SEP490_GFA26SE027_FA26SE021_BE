using BizConnect.Contracts.Iam.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Configuration;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Infrastructure.External;
// Only the audited IAM authorities are supported here: the local development host and the IAM
// container of the Compose deployment. A different authority requires an explicit approved destination
// contract; HTTPS alone is not a credential-egress allowlist.
public sealed class IamHttpIdentity(HttpClient client, string? baseUrl, IConfiguration configuration) : IIamIdentity, IDisposable
{
    private readonly IamTokenValidator tokens = new(configuration);

    private static bool AuditedAuthority(Uri uri) =>
        uri.Host == "localhost" && uri.Port == 5100 || uri.Host == "iam-service" && uri.Port == 8443;

    private Uri BaseUri()
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !AuditedAuthority(uri) || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new BusinessException(503, "IAM_DEPENDENCY_UNAVAILABLE");
        return uri;
    }

    public async Task<VerifiedAccount> AccountAsync(string bearer, CancellationToken ct)
    {
        var expectedAccount = await tokens.AccountAsync(bearer, ct);
        using var channel = GrpcChannel.ForAddress(BaseUri(), new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
        var iamClient = new IamAccountService.IamAccountServiceClient(channel);
        var headers = new Metadata
        {
            {
                "Authorization",
                $"Bearer {bearer}"}
        };
        try
        {
            var profile = await iamClient.GetAccountProfileAsync(new GetAccountProfileRequest(), headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);
            if (!Guid.TryParse(profile.AccountId, out var accountId) || accountId != expectedAccount || profile.Status != "ACTIVE")
                throw new BusinessException(401, "UNAUTHORIZED");
            var verified = !string.IsNullOrWhiteSpace(profile.EmailVerifiedAt) && DateTimeOffset.TryParse(profile.EmailVerifiedAt, out _);
            return new VerifiedAccount(accountId, verified);
        }
        catch (RpcException ex)when (ex.StatusCode == StatusCode.Unauthenticated)
        {
            throw new BusinessException(401, "UNAUTHORIZED");
        }
        catch (RpcException ex)when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            throw new BusinessException(403, "IAM_ACCESS_DENIED");
        }
        catch (RpcException transportError)when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            throw new BusinessException(503, "IAM_DEPENDENCY_UNAVAILABLE");
        }
        catch (RpcException)
        {
            throw new BusinessException(503, "GRPC_DEPENDENCY_REJECTED");
        }
    }

    public async Task<IamScope> ScopeAsync(string bearer, string scopeType, Guid? scopeId, CancellationToken ct)
    {
        await tokens.AccountAsync(bearer, ct);
        Rules.Require(scopeType == "PLATFORM" && scopeId is null || scopeType is "TENANT" or "COMPANY" && scopeId is not null && scopeId != Guid.Empty, 403, "SYSTEM_ROLE_SCOPE_REQUIRED");
        using var channel = GrpcChannel.ForAddress(BaseUri(), new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
        var iamClient = new IamAccountService.IamAccountServiceClient(channel);
        var headers = new Metadata
        {
            {
                "Authorization",
                $"Bearer {bearer}"}
        };
        try
        {
            var response = await iamClient.GetEffectivePermissionsAsync(new GetEffectivePermissionsRequest { ScopeType = scopeType, ScopeId = scopeId?.ToString("D") ?? string.Empty }, headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);
            if (response.ScopeType != scopeType)
                throw new BusinessException(503, "IAM_INVALID_RESPONSE");
            if (scopeId is null && !string.IsNullOrEmpty(response.ScopeId))
                throw new BusinessException(503, "IAM_INVALID_RESPONSE");
            if (scopeId is not null && (!Guid.TryParse(response.ScopeId, out var actualId) || actualId != scopeId))
                throw new BusinessException(503, "IAM_INVALID_RESPONSE");
            if (response.Roles.Count > 1)
                throw new BusinessException(503, "IAM_INVALID_RESPONSE");
            var result = new List<IamRole>();
            foreach (var role in response.Roles)
            {
                if (string.IsNullOrWhiteSpace(role.Code) || role.Code.Length > 100 || role.Type is not ("SYSTEM" or "CUSTOM"))
                    throw new BusinessException(503, "IAM_INVALID_RESPONSE");
                result.Add(new(role.Code, role.Type));
            }

            return new IamScope(scopeType, scopeId, result, response.Permissions.ToArray());
        }
        catch (RpcException ex)when (ex.StatusCode == StatusCode.Unauthenticated)
        {
            throw new BusinessException(401, "UNAUTHORIZED");
        }
        catch (RpcException ex)when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            throw new BusinessException(403, "IAM_ACCESS_DENIED");
        }
        catch (RpcException transportError)when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            throw new BusinessException(503, "IAM_DEPENDENCY_UNAVAILABLE");
        }
        catch (RpcException)
        {
            throw new BusinessException(503, "GRPC_DEPENDENCY_REJECTED");
        }
    }

    public async Task<bool> HasCompanyAccessAsync(string bearer, CancellationToken ct)
    {
        await tokens.AccountAsync(bearer, ct);
        using var channel = GrpcChannel.ForAddress(BaseUri(), new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
        var iamClient = new IamAccountService.IamAccountServiceClient(channel);
        var headers = new Metadata
        {
            {
                "Authorization",
                $"Bearer {bearer}"}
        };
        try
        {
            var response = await iamClient.GetCompanyAccessAsync(new GetCompanyAccessRequest(), headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);
            // An association administrator's account stays bound to its association, so IAM would refuse it as an owner at approval.
            Rules.Require(!response.AdministersAssociation, 409, "ACCOUNT_ADMINISTERS_ASSOCIATION");
            if (!response.HasAccess)
                return false;
            if (response.ScopeType != "COMPANY" || !Guid.TryParse(response.ScopeId, out var companyId) || companyId == Guid.Empty)
                throw new BusinessException(503, "IAM_INVALID_RESPONSE");
            return true;
        }
        catch (RpcException ex)when (ex.StatusCode == StatusCode.Unauthenticated)
        {
            throw new BusinessException(401, "UNAUTHORIZED");
        }
        catch (RpcException ex)when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            throw new BusinessException(403, "IAM_ACCESS_DENIED");
        }
        catch (RpcException transportError)when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            throw new BusinessException(503, "IAM_DEPENDENCY_UNAVAILABLE");
        }
        catch (RpcException)
        {
            throw new BusinessException(503, "GRPC_DEPENDENCY_REJECTED");
        }
    }

    public void Dispose() => client.Dispose();
}
