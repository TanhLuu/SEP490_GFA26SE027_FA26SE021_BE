using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit;
public sealed class AllowanceAssociationQuestionLimitQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null) : MembershipAllowanceContext(store, actor, clock, tenants, mediator, platformQuota, assistant), IRequestHandler<AllowanceAssociationQuestionLimitQuery, long>
{
    public async Task<long> Handle(AllowanceAssociationQuestionLimitQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        await actor.AssociationAsync(tenant, ct);
        return await mediator.Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceQuestionLimit.AllowanceQuestionLimitQuery(tenant), ct);
    }
}
