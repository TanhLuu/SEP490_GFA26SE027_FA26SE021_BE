using MediatR;

using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;
public sealed class GetTenantApplicationQueryHandler(MembershipApplicationActions actions) : IRequestHandler<GetTenantApplicationQuery, MembershipApplicationView>
{
    public async Task<MembershipApplicationView> Handle(GetTenantApplicationQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.ApplicationId;
        var ct = cancellationToken;
        return await actions.ViewAsync(await actions.ReviewApplicationAsync(tenantId, id, ct), ct, true);
    }
}
