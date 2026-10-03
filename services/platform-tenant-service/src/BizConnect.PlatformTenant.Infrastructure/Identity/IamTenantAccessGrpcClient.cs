using BizConnect.Contracts.Iam.V1;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Options;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class IamTenantAccessGrpcClient(IOptions<IamGrpcOptions> options)
    : IIamTenantAccessService
{
    private readonly IamGrpcOptions _options = options.Value;

    public Task PrepareAssociationAdminAccessAsync(
        Guid commandId,
        Guid accountId,
        Guid tenantId,
        CancellationToken cancellationToken) =>
        SendAsync(
            commandId,
            accountId,
            tenantId,
            prepare: true,
            cancellationToken);

    public Task ActivateAssociationAdminAccessAsync(
        Guid commandId,
        Guid accountId,
        Guid tenantId,
        CancellationToken cancellationToken) =>
        SendAsync(
            commandId,
            accountId,
            tenantId,
            prepare: false,
            cancellationToken);

    private async Task SendAsync(
        Guid commandId,
        Guid accountId,
        Guid tenantId,
        bool prepare,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Address)
            || !Uri.TryCreate(_options.Address, UriKind.Absolute, out var address))
        {
            throw new ServiceUnavailableException("IAM gRPC address is not configured.");
        }

        using var channel = GrpcChannel.ForAddress(address);
        var client = new IamTenantAccess.IamTenantAccessClient(channel);
        var request = new AssociationAdminAccessRequest
        {
            CommandId = commandId.ToString(),
            AccountId = accountId.ToString(),
            TenantId = tenantId.ToString()
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        try
        {
            var response = prepare
                ? await client.PrepareAssociationAdminAccessAsync(
                    request,
                    deadline: DateTime.UtcNow.AddSeconds(_options.TimeoutSeconds),
                    cancellationToken: timeout.Token)
                : await client.ActivateAssociationAdminAccessAsync(
                    request,
                    deadline: DateTime.UtcNow.AddSeconds(_options.TimeoutSeconds),
                    cancellationToken: timeout.Token);
            IamTenantAccessFailureClassifier.EnsureSuccess(response);
        }
        catch (RpcException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (RpcException exception)
        {
            throw IamTenantAccessFailureClassifier.MapTransportFailure(exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException(
                "IAM gRPC tenant-access request timed out.",
                exception);
        }
    }
}
