using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
public abstract class AiAssistantAccountReaderContext(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient? billing, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly TimeProvider clock = clock;
    protected readonly IBillingMembershipFeeClient? billing = billing;
    protected readonly MediatR.ISender mediator = mediator;
    protected readonly IPlatformMembershipQuota? platformQuota = platformQuota;
}
