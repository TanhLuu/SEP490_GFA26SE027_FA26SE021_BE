using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;

public sealed class GetMembershipHistoryQueryHandler(MembershipLifecycleService lifecycle) : IRequestHandler<GetMembershipHistoryQuery, IReadOnlyList<MembershipHistory>>
{
    public Task<IReadOnlyList<MembershipHistory>> Handle(GetMembershipHistoryQuery request, CancellationToken cancellationToken)
        => lifecycle.HistoryAsync(request.TenantId, request.MembershipId, cancellationToken);
}
