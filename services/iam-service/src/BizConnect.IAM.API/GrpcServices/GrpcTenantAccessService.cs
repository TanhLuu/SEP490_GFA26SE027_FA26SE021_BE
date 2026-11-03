using BizConnect.Contracts.Iam.V1;
using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.IAM.API.GrpcServices;

[Authorize(AuthenticationSchemes = PlatformServiceAuthentication.SchemeName)]
public sealed class GrpcTenantAccessService(MediatR.ISender mediator) : IamTenantAccess.IamTenantAccessBase
{
    private async Task<AssociationAdminAccessResponse> ExecuteAsync(AssociationAdminAccessRequest request, string action, ServerCallContext context)
    {
        var user = context.GetHttpContext().User;
        if (!Guid.TryParse(user.FindFirst("tenant_id")?.Value, out var authTenant) ||
            !Guid.TryParse(request.TenantId, out var reqTenant) || authTenant != reqTenant ||
            !Guid.TryParse(request.CommandId, out var commandId) ||
            !Guid.TryParse(request.AccountId, out var accountId))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_TENANT_SCOPE_MISMATCH"));
        }

        try
        {
            var command = new PlatformTenantAccessCommand(commandId, accountId, reqTenant, request.LifecycleVersion, action);
            var result = await mediator.Send(command, context.CancellationToken);
            return new AssociationAdminAccessResponse
            {
                Succeeded = true,
                AlreadyApplied = result.AlreadyApplied,
                ErrorCode = string.Empty,
                Message = result.State
            };
        }
        catch (BizConnect.IAM.Application.Common.IamException ex)
        {
            return new AssociationAdminAccessResponse
            {
                Succeeded = false,
                AlreadyApplied = false,
                ErrorCode = ex.Code,
                Message = ex.Message
            };
        }
    }

    public override Task<AssociationAdminAccessResponse> PrepareAssociationAdminAccess(AssociationAdminAccessRequest request, ServerCallContext context)
        => ExecuteAsync(request, "PREPARE", context);

    public override Task<AssociationAdminAccessResponse> RevokeAssociationAdminAccess(AssociationAdminAccessRequest request, ServerCallContext context)
        => ExecuteAsync(request, "REVOKE", context);

    public override Task<AssociationAdminAccessResponse> ActivateAssociationAdminAccess(AssociationAdminAccessRequest request, ServerCallContext context)
        => ExecuteAsync(request, "ACTIVATE", context);
}
