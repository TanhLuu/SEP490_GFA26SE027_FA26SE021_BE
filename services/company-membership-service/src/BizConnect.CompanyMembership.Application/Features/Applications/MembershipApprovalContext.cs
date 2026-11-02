using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications;
public abstract class MembershipApprovalContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, IMembershipStore memberships, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly MediatR.ISender quota = quota;
    protected readonly IMembershipStore memberships = memberships;
    protected readonly MediatR.ISender mediator = mediator;
}
