using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Applications;
public sealed class MembershipApprovalActions(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IMembershipStore memberships)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly IMembershipStore memberships = memberships;
}
