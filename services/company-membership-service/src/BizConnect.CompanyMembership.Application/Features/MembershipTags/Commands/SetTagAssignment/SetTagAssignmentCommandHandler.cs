using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Commands.SetTagAssignment;

public sealed class SetTagAssignmentCommandHandler(MembershipMetadataService metadata) : IRequestHandler<SetTagAssignmentCommand, Unit>
{
    public async Task<Unit> Handle(SetTagAssignmentCommand request, CancellationToken cancellationToken)
    {
        await metadata.AssignAsync(request.TenantId, request.MembershipId, request.TagId, request.Assign, request.Input, cancellationToken);
        return Unit.Value;
    }
}
