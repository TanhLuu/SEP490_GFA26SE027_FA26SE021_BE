using BizConnect.CompanyMembership.Application.Features.Companies;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;

public sealed record CommunityAdminsQuery(Guid TenantId) : IRequest<IReadOnlyList<Guid>>;

public sealed class CommunityAdminsQueryHandler(ICompanyOwnerLookup owners)
    : IRequestHandler<CommunityAdminsQuery, IReadOnlyList<Guid>>
{
    public Task<IReadOnlyList<Guid>> Handle(CommunityAdminsQuery request, CancellationToken ct) =>
        owners.AssociationAdminsAsync(request.TenantId, ct);
}
