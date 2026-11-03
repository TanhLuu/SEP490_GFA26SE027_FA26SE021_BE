using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
public sealed class AiAssistantAccountReaderActions(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient? billing, IPlatformMembershipQuota? platformQuota = null)
{
    private readonly ICompanyDataStore store = store;
    private readonly TimeProvider clock = clock;
    private readonly IBillingMembershipFeeClient? billing = billing;
    private readonly IPlatformMembershipQuota? platformQuota = platformQuota;
}
