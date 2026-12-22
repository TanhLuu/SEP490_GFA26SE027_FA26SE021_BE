using BizConnect.IAM.Application.Features.B2B.Queries.GetCompanyRepresentation;
using System.Security.Claims;
using BizConnect.Contracts.Iam.V1;
using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Features.Accounts.Queries.GetMyProfile;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetEffectivePermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetMyAssociationBinding;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetMyCompanyAccess;
using BizConnect.IAM.Domain.Enums;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.IAM.API.GrpcServices;

[Authorize]
public sealed class GrpcAccountService(IMediator mediator) : IamAccountService.IamAccountServiceBase
{
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public override async Task<AccountProfileResponse> GetAccountProfile(GetAccountProfileRequest request, ServerCallContext context)
    {
        var user = context.GetHttpContext().User;
        var sub = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        if (!Guid.TryParse(sub, out var accountId))
            throw new RpcException(new Status(StatusCode.Unauthenticated, "UNAUTHENTICATED"));

        if (Guid.TryParse(request.AccountId, out var reqId) && reqId != Guid.Empty && reqId != accountId)
            throw new RpcException(new Status(StatusCode.PermissionDenied, "FORBIDDEN"));

        try
        {
            var profile = await mediator.Send(new GetMyProfileQuery(accountId), context.CancellationToken);
            return new AccountProfileResponse
            {
                AccountId = profile.AccountId.ToString("D"),
                Email = profile.Email,
                DisplayName = profile.DisplayName,
                Phone = profile.Phone ?? string.Empty,
                Status = profile.Status,
                EmailVerifiedAt = profile.EmailVerifiedAt?.ToString("O") ?? string.Empty
            };
        }
        catch (BizConnect.IAM.Application.Common.IamException ex)
        {
            var status = ex.Kind switch
            {
                BizConnect.IAM.Application.Common.ErrorKind.NotFound => StatusCode.NotFound,
                BizConnect.IAM.Application.Common.ErrorKind.Forbidden => StatusCode.PermissionDenied,
                _ => StatusCode.Internal
            };
            throw new RpcException(new Status(status, ex.Code));
        }
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public override async Task<EffectivePermissionsResponse> GetEffectivePermissions(GetEffectivePermissionsRequest request, ServerCallContext context)
    {
        if (!Enum.TryParse<ScopeType>(request.ScopeType, false, out var scopeType) || !Enum.IsDefined(scopeType))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_SCOPE_TYPE"));

        Guid? scopeId = null;
        if (!string.IsNullOrWhiteSpace(request.ScopeId))
        {
            if (!Guid.TryParse(request.ScopeId, out var parsedScopeId) || parsedScopeId == Guid.Empty)
                throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_SCOPE_ID"));
            scopeId = parsedScopeId;
        }

        try
        {
            var permissions = await mediator.Send(new GetEffectivePermissionsQuery(scopeType, scopeId), context.CancellationToken);
            var response = new EffectivePermissionsResponse
            {
                ScopeType = permissions.ScopeType.ToString(),
                ScopeId = permissions.ScopeId?.ToString("D") ?? string.Empty,
                MfaVerified = permissions.MfaVerified
            };
            foreach (var r in permissions.Roles)
            {
                response.Roles.Add(new RoleItem { Code = r.Code, Name = r.Code, Type = r.Type });
            }
            foreach (var p in permissions.Permissions)
            {
                response.Permissions.Add(p);
            }
            return response;
        }
        catch (BizConnect.IAM.Application.Common.IamException ex)
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, ex.Code));
        }
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public override async Task<CompanyAccessResponse> GetCompanyAccess(GetCompanyAccessRequest request, ServerCallContext context)
    {
        var access = await mediator.Send(new GetMyCompanyAccessQuery(), context.CancellationToken);
        if (access is null)
        {
            return new CompanyAccessResponse
            {
                HasAccess = false,
                AdministersAssociation = await mediator.Send(new GetMyAssociationBindingQuery(), context.CancellationToken)
            };
        }

        var response = new CompanyAccessResponse
        {
            HasAccess = true,
            ScopeType = access.ScopeType.ToString(),
            ScopeId = access.ScopeId?.ToString("D") ?? string.Empty,
            MfaVerified = access.MfaVerified
        };
        foreach (var r in access.Roles)
        {
            response.Roles.Add(new RoleItem { Code = r.Code, Name = r.Code, Type = r.Type });
        }
        foreach (var p in access.Permissions)
        {
            response.Permissions.Add(p);
        }
        return response;
    }

    [Authorize(AuthenticationSchemes = B2BLookupAuthentication.SchemeName)]
    public override async Task<VerifyRepresentationResponse> VerifyRepresentation(VerifyRepresentationRequest request, ServerCallContext context)
    {
        var user = context.GetHttpContext().User;
        if (!Guid.TryParse(request.CompanyId, out var companyId) || companyId == Guid.Empty ||
            user.FindFirst("company_id")?.Value != companyId.ToString("D") ||
            !Guid.TryParse(request.AccountId, out var accountId) || accountId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "SERVICE_COMPANY_SCOPE_MISMATCH"));
        }

        var rep = await mediator.Send(new GetCompanyRepresentationQuery(companyId, accountId), context.CancellationToken);
        return new VerifyRepresentationResponse
        {
            CompanyId = rep.CompanyId.ToString("D"),
            AccountId = rep.AccountId.ToString("D"),
            Represents = rep.Represents
        };
    }
}
