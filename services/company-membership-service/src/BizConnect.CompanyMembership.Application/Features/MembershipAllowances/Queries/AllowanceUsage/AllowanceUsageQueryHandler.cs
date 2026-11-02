using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceUsage;
public sealed class AllowanceUsageQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null) : MembershipAllowanceContext(store, actor, clock, tenants, mediator, platformQuota, assistant), IRequestHandler<AllowanceUsageQuery, MembershipAllowancesView>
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
        return await mediator.Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceReadUsage.AllowanceReadUsageQuery(tenant, company), ct);
    }
}
