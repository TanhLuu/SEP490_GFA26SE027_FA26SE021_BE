using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Queries.GetChangeRequest;

public sealed class GetChangeRequestQueryHandler(MembershipLifecycleService lifecycle) : IRequestHandler<GetChangeRequestQuery, MembershipChangeRequest>
{
    public Task<MembershipChangeRequest> Handle(GetChangeRequestQuery request, CancellationToken cancellationToken)
        => lifecycle.ChangeAsync(request.ScopeId, request.MembershipId, request.RequestId, request.Owner, cancellationToken);
}
