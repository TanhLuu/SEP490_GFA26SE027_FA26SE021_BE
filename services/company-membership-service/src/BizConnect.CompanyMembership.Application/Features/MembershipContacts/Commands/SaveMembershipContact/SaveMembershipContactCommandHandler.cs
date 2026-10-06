using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipContacts.Commands.SaveMembershipContact;

public sealed class SaveMembershipContactCommandHandler(MembershipMetadataService metadata) : IRequestHandler<SaveMembershipContactCommand, MembershipContact>
{
    public Task<MembershipContact> Handle(SaveMembershipContactCommand request, CancellationToken cancellationToken)
        => metadata.WriteContactAsync(request.TenantId, request.MembershipId, request.ContactId, request.Input, cancellationToken);
}
