using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListApplicationRequirements;

public sealed class ListApplicationRequirementsQueryHandler(MembershipApplicationService applications) : IRequestHandler<ListApplicationRequirementsQuery, IReadOnlyList<MembershipApplicationRequirement>>
{
    public Task<IReadOnlyList<MembershipApplicationRequirement>> Handle(ListApplicationRequirementsQuery request, CancellationToken cancellationToken)
        => applications.RequirementsAsync(request.ApplicationId, cancellationToken);
}
