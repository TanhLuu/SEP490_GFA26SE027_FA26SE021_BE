using BizConnect.Contracts.Iam.V1;
using BizConnect.Http;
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
        if (!TrustedEndpoint.TryResolve(configuration["IamOwnerProvisioning:BaseUrl"], configuration["IamOwnerProvisioning:AllowedAuthority"], TrustedEndpointOptions.HttpsOnly, out var uri))
            throw new BusinessException(503, "IAM_OWNER_DESTINATION_NOT_CONFIGURED");
        var headers = new Metadata { { "Authorization", $"Bearer {await credentials.GetAsync(command.CompanyId, ct)}" } };
        var request = new CompanyOwnerAccessRequest
        {
            CommandId = command.CommandId.ToString("D"),
            AccountId = command.AccountId.ToString("D"),
            CompanyId = command.CompanyId.ToString("D"),
            LifecycleVersion = command.LifecycleVersion,
            Action = command.Action
        };
        CompanyOwnerAccessResponse response;
        try
        {
            using var channel = GrpcChannel.ForAddress(uri, new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
            response = await new IamCompanyAccess.IamCompanyAccessClient(channel)
                .AssignCompanyOwnerAccessAsync(request, headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);
        }
        catch (RpcException ex)
        {
            // Every failure is a retryable 503 for the outbox; the code only tells operators why.
            throw new BusinessException(503, ex.StatusCode switch
            {
                StatusCode.AlreadyExists or StatusCode.FailedPrecondition => "IAM_OWNER_HTTP_409",
                StatusCode.PermissionDenied => "IAM_OWNER_HTTP_403",
                StatusCode.Unauthenticated => "IAM_OWNER_HTTP_401",
                StatusCode.InvalidArgument => "IAM_OWNER_HTTP_400",
                _ => "IAM_OWNER_UNAVAILABLE"
            });
        }
        Guid? assignment = Guid.TryParse(response.AssignmentId, out var parsed) && parsed != Guid.Empty ? parsed : null;
        if (response.State is not ("ACTIVE" or "INACTIVE") || response.State == "ACTIVE" && assignment is null
            || response.State == "INACTIVE" && (!response.AlreadyApplied || !string.IsNullOrWhiteSpace(response.AssignmentId)))
            throw new BusinessException(503, "IAM_OWNER_INVALID_RESPONSE");
        return new CompanyOwnerAccessResult(response.State, response.AlreadyApplied, assignment);
    }

    public void Dispose() => client.Dispose();
}
