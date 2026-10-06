using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipContacts.Commands.DeleteMembershipContact;

public sealed class DeleteMembershipContactCommandHandler(MembershipMetadataService metadata) : IRequestHandler<DeleteMembershipContactCommand, Unit>
{
    public async Task<Unit> Handle(DeleteMembershipContactCommand request, CancellationToken cancellationToken)
    {
        await metadata.DeleteContactAsync(request.TenantId, request.MembershipId, request.ContactId, request.Input, cancellationToken);
        return Unit.Value;
    }
}
