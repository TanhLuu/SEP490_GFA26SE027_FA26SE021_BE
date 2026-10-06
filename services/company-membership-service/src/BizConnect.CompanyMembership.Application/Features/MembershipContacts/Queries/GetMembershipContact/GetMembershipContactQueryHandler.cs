using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipContacts.Queries.GetMembershipContact;

public sealed class GetMembershipContactQueryHandler(MembershipMetadataService metadata) : IRequestHandler<GetMembershipContactQuery, MembershipContact>
{
    public async Task<MembershipContact> Handle(GetMembershipContactQuery request, CancellationToken cancellationToken)
        => (await metadata.ContactsAsync(request.TenantId, request.MembershipId, cancellationToken))
            .SingleOrDefault(x => x.MembershipContactId == request.ContactId) ?? throw new BusinessException(404, "CONTACT_NOT_FOUND");
}
