using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.Contracts.Iam.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Configuration;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Infrastructure.External;
public sealed class IamCompanyOwnerClient(HttpClient client, JwtIamCompanyOwnerCredentials credentials, IConfiguration configuration) : IIamCompanyOwnerClient, IDisposable
{
    public async Task<CompanyOwnerAccessResult> ExecuteAsync(CompanyOwnerAccessCommand command, CancellationToken ct)
    {
        var authority = configuration["IamOwnerProvisioning:AllowedAuthority"];
        if (string.IsNullOrWhiteSpace(authority) || !Uri.TryCreate(configuration["IamOwnerProvisioning:BaseUrl"], UriKind.Absolute, out var uri) || uri.Scheme != "https" || !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new BusinessException(503, "IAM_OWNER_DESTINATION_NOT_CONFIGURED");
        var useGrpc = configuration.GetValue("IamOwnerProvisioning:UseGrpc", false);
        if (useGrpc)
        {
            try
            {
                var token = await credentials.GetAsync(command.CompanyId, ct);
                using var channel = GrpcChannel.ForAddress(uri, new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
                var iamClient = new IamCompanyAccess.IamCompanyAccessClient(channel);
                var headers = new Metadata
                {
                    {
                        "Authorization",
                        $"Bearer {token}"}
                };
                var request = new CompanyOwnerAccessRequest
                {
                    CommandId = command.CommandId.ToString("D"),
                    AccountId = command.AccountId.ToString("D"),
                    CompanyId = command.CompanyId.ToString("D"),
                    LifecycleVersion = command.LifecycleVersion,
                    Action = command.Action
                };
                var response = await iamClient.AssignCompanyOwnerAccessAsync(request, headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);
                if (response.State is not ("ACTIVE" or "INACTIVE") || response.State == "ACTIVE" && (string.IsNullOrWhiteSpace(response.AssignmentId) || !Guid.TryParse(response.AssignmentId, out var aid) || aid == Guid.Empty) || response.State == "INACTIVE" && (!response.AlreadyApplied || !string.IsNullOrWhiteSpace(response.AssignmentId)))
                    throw new BusinessException(503, "IAM_OWNER_INVALID_RESPONSE");
                Guid? assignmentGuid = Guid.TryParse(response.AssignmentId, out var parsedGuid) && parsedGuid != Guid.Empty ? parsedGuid : null;
                return new CompanyOwnerAccessResult(response.State, response.AlreadyApplied, assignmentGuid);
            }
            catch (RpcException ex)when (ex.StatusCode is StatusCode.AlreadyExists or StatusCode.FailedPrecondition)
            {
                throw new BusinessException(503, "IAM_OWNER_HTTP_409");
            }
            catch (RpcException ex)when (ex.StatusCode == StatusCode.PermissionDenied)
            {
                throw new BusinessException(503, "IAM_OWNER_HTTP_403");
            }
            catch (RpcException transportError)when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
            {
                return await ExecuteRestAsync(uri, command, ct);
            }
            catch (RpcException error)when (error.StatusCode == StatusCode.Unauthenticated)
            {
                throw new BusinessException(503, "IAM_OWNER_HTTP_401");
            }
            catch (RpcException error)when (error.StatusCode == StatusCode.InvalidArgument)
            {
                throw new BusinessException(503, "IAM_OWNER_HTTP_400");
            }
            catch (RpcException)
            {
                throw new BusinessException(503, "IAM_OWNER_UNAVAILABLE");
            }
        }

        return await ExecuteRestAsync(uri, command, ct);
    }

    private async Task<CompanyOwnerAccessResult> ExecuteRestAsync(Uri uri, CompanyOwnerAccessCommand command, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, "/api/internal/company/owner-access"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await credentials.GetAsync(command.CompanyId, ct));
        request.Content = JsonContent.Create(command);
        try
        {
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new BusinessException(503, $"IAM_OWNER_HTTP_{(int)response.StatusCode}");
            var result = await response.Content.ReadFromJsonAsync<CompanyOwnerAccessResult>(cancellationToken: ct);
            if (result is null || result.State is not ("ACTIVE" or "INACTIVE") || result.State == "ACTIVE" && (result.AssignmentId is null || result.AssignmentId == Guid.Empty) || result.State == "INACTIVE" && (!result.AlreadyApplied || result.AssignmentId is not null))
                throw new BusinessException(503, "IAM_OWNER_INVALID_RESPONSE");
            return result;
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "IAM_OWNER_TIMEOUT");
        }
        catch (HttpRequestException)
        {
            throw new BusinessException(503, "IAM_OWNER_UNAVAILABLE");
        }
        catch (JsonException)
        {
            throw new BusinessException(503, "IAM_OWNER_INVALID_RESPONSE");
        }
    }

    public void Dispose() => client.Dispose();
}
