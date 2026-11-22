using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public sealed class MembershipLeaveActions(ICompanyDataStore store)
{
    private readonly ICompanyDataStore store = store;
}
