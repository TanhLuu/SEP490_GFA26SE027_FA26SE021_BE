using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota;
public abstract class MembershipQuotaGuardContext(ICompanyDataStore store, IPlatformMembershipQuota policy, ICompanyQueryStore queries, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IPlatformMembershipQuota policy = policy;
    protected readonly ICompanyQueryStore queries = queries;
    protected readonly MediatR.ISender mediator = mediator;
}
