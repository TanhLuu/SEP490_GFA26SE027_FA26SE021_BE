using BizConnect.Contracts.Iam.V1;
using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Features.Authorization.Commands.CompanyOwnerAccess;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.IAM.API.GrpcServices;

[Authorize(AuthenticationSchemes = CompanyServiceAuthentication.SchemeName)]
public sealed class GrpcCompanyAccessService(MediatR.ISender mediator) : IamCompanyAccess.IamCompanyAccessBase
{
    public override async Task<CompanyOwnerAccessResponse> AssignCompanyOwnerAccess(CompanyOwnerAccessRequest request, ServerCallContext context)
    {
        var user = context.GetHttpContext().User;
        if (!Guid.TryParse(user.FindFirst("company_id")?.Value, out var authCompany) ||
            !Guid.TryParse(request.CompanyId, out var reqCompany) || authCompany != reqCompany ||
            !Guid.TryParse(request.CommandId, out var commandId) ||
            !Guid.TryParse(request.AccountId, out var accountId))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_COMPANY_SCOPE_MISMATCH"));
        }

        try
        {
            var command = new CompanyOwnerAccessCommand(commandId, accountId, reqCompany, request.LifecycleVersion, request.Action);
            var result = await mediator.Send(command, context.CancellationToken);
            return new CompanyOwnerAccessResponse
            {
                State = result.State,
                AssignmentId = result.AssignmentId?.ToString("D") ?? string.Empty,
                AlreadyApplied = result.AlreadyApplied
            };
        }
        catch (BizConnect.IAM.Application.Common.IamException ex)
        {
            var status = ex.Kind switch
            {
                BizConnect.IAM.Application.Common.ErrorKind.Conflict => StatusCode.AlreadyExists,
                BizConnect.IAM.Application.Common.ErrorKind.Forbidden => StatusCode.PermissionDenied,
                _ => StatusCode.InvalidArgument
            };
            throw new RpcException(new Status(status, ex.Code));
        }
    }
}
