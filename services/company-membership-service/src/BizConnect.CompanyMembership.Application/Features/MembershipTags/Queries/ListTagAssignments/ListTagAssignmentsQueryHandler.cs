using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Queries.ListTagAssignments;

public sealed class ListTagAssignmentsQueryHandler(MembershipMetadataService metadata) : IRequestHandler<ListTagAssignmentsQuery, IReadOnlyList<MembershipTag>>
{
    public Task<IReadOnlyList<MembershipTag>> Handle(ListTagAssignmentsQuery request, CancellationToken cancellationToken)
        => metadata.AssignmentsAsync(request.TenantId, request.MembershipId, cancellationToken);
}
