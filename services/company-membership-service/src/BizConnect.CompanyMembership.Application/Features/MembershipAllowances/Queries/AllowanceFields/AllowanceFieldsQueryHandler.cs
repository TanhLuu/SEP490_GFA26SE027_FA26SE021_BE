using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceFields;
public sealed class AllowanceFieldsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null) : MembershipAllowanceContext(store, actor, clock, tenants, mediator, platformQuota, assistant), IRequestHandler<AllowanceFieldsQuery, IReadOnlyList<AllowanceField>>
{
    public async Task<IReadOnlyList<AllowanceField>> Handle(AllowanceFieldsQuery request, CancellationToken ct)
    {
        await actor.ApplicantAsync(ct);
        return MembershipAllowanceFields.All;
    }
}
