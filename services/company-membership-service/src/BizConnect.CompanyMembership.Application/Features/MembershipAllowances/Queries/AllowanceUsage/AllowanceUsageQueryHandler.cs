using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceUsage;
public sealed class AllowanceUsageQueryHandler(MembershipAllowanceActions membershipAllowanceActions, IBusinessActor actor) : IRequestHandler<AllowanceUsageQuery, MembershipAllowancesView>
{
    public async Task<MembershipAllowancesView> Handle(AllowanceUsageQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var company = request.company;
        var association = request.association;
        if (association)
            await actor.AssociationAsync(tenant, ct);
        else
            await actor.OwnerAsync(company, ct);
        return await membershipAllowanceActions.AllowanceReadUsageAsync(tenant, company, ct);
    }
}
