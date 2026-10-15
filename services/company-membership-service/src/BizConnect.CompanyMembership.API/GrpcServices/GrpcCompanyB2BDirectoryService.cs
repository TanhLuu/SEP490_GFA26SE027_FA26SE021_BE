using BizConnect.Contracts.Company.V1;
using BizConnect.CompanyMembership.API.Security;
using BizConnect.CompanyMembership.Application.Features.B2B;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.CompanyMembership.API.GrpcServices;

[Authorize(AuthenticationSchemes = B2BLookupAuthentication.SchemeName)]
public sealed class GrpcCompanyB2BDirectoryService(IMediator mediator) : CompanyB2BDirectoryService.CompanyB2BDirectoryServiceBase
{
    private static B2BCompanySnapshotResponse MapSnapshot(B2BCompanySnapshot s)
    {
        var response = new B2BCompanySnapshotResponse
        {
            CompanyId = s.CompanyId.ToString("D"),
            DisplayName = s.DisplayName,
            Description = s.Description ?? string.Empty,
            LogoObjectKey = s.LogoObjectKey ?? string.Empty,
            ProfileVisibility = s.ProfileVisibility,
            Status = s.Status,
            SourceVersion = s.SourceVersion,
            UpdatedAt = s.UpdatedAt.ToString("O")
        };

        foreach (var ind in s.Industries)
        {
            response.Industries.Add(new B2BIndustryItem
            {
                IndustryId = ind.IndustryId.ToString("D"),
                IndustryName = ind.IndustryName,
                IsPrimary = ind.IsPrimary
            });
        }

        foreach (var cap in s.Capabilities)
        {
            response.Capabilities.Add(new B2BCapabilityItem
            {
                CapabilityId = cap.CapabilityId.ToString("D"),
                Name = cap.Name,
                Description = cap.Description,
                VisibilityLevel = cap.VisibilityLevel,
                Status = cap.Status
            });
        }

        foreach (var mem in s.Memberships)
        {
            response.Memberships.Add(new B2BMembershipItem
            {
                MembershipId = mem.MembershipId.ToString("D"),
                TenantId = mem.TenantId.ToString("D"),
                PackageId = mem.PackageId?.ToString("D") ?? "",
                Status = mem.Status,
                SourceVersion = mem.SourceVersion,
                UpdatedAt = mem.UpdatedAt.ToString("O")
            });
        }

        return response;
    }

    public override async Task<B2BCompanySnapshotResponse> GetCompanySnapshot(GetCompanySnapshotRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.CompanyId, out var companyId) || companyId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_COMPANY_ID"));
        }

        var snapshot = await mediator.Send(new GetB2BCompanySnapshotQuery(companyId), context.CancellationToken);
        return MapSnapshot(snapshot);
    }

    public override async Task<B2BCompanyPageResponse> GetCompanyPage(GetCompanyPageRequest request, ServerCallContext context)
    {
        Guid? after = string.IsNullOrWhiteSpace(request.After) ? null : Guid.Parse(request.After);
        int size = request.HasSize ? request.Size : 100;

        var snapshots = await mediator.Send(new GetB2BCompanyPageQuery(after, size), context.CancellationToken);
        var response = new B2BCompanyPageResponse();
        foreach (var s in snapshots)
        {
            response.Snapshots.Add(MapSnapshot(s));
        }
        return response;
    }
}
