using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyContacts;

public sealed class ListCompanyContactsQueryHandler(MembershipMetadataService metadata) : IRequestHandler<ListCompanyContactsQuery, IReadOnlyList<MembershipContact>>
{
    public Task<IReadOnlyList<MembershipContact>> Handle(ListCompanyContactsQuery request, CancellationToken cancellationToken)
        => metadata.OwnerContactsAsync(request.CompanyId, request.MembershipId, cancellationToken);
}
