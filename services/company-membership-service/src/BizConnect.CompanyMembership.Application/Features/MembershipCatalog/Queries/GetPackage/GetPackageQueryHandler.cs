using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;
public sealed class GetPackageQueryHandler(MembershipCatalogActions actions, IPlatformMembershipQuota? platformQuota = null) : IRequestHandler<GetPackageQuery, MembershipPackageView>
{
    public async Task<MembershipPackageView> Handle(GetPackageQuery request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return MembershipPackageView.From(r, await MembershipPackageView.AssistantEnabledAsync(platformQuota, request.TenantId, cancellationToken));
    }

    private Task<MembershipPackage> HandleCoreAsync(GetPackageQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.PackageId;
        var ct = cancellationToken;
        return actions.PackageAsync(tenantId, id, ct);
    }
}
