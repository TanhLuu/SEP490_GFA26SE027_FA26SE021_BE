using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipContacts.Queries.ListMembershipContacts;

public sealed class ListMembershipContactsQueryHandler(MembershipMetadataService metadata) : IRequestHandler<ListMembershipContactsQuery, IReadOnlyList<MembershipContact>>
{
    public Task<IReadOnlyList<MembershipContact>> Handle(ListMembershipContactsQuery request, CancellationToken cancellationToken)
        => metadata.ContactsAsync(request.TenantId, request.MembershipId, cancellationToken);
}
