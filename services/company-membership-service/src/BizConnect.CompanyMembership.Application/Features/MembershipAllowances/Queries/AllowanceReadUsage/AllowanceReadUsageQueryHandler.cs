using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceReadUsage;
public sealed class AllowanceReadUsageQueryHandler(MembershipAllowanceActions membershipAllowanceActions) : IRequestHandler<AllowanceReadUsageQuery, MembershipAllowancesView>
{
    public Task<MembershipAllowancesView> Handle(AllowanceReadUsageQuery request, CancellationToken ct) => membershipAllowanceActions.AllowanceReadUsageAsync(request.tenant, request.company, ct);
}
