using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Commands.CreateChangeRequest;

public sealed class CreateChangeRequestCommandHandler(MembershipLifecycleService lifecycle) : IRequestHandler<CreateChangeRequestCommand, MembershipChangeRequest>
{
    public Task<MembershipChangeRequest> Handle(CreateChangeRequestCommand request, CancellationToken cancellationToken)
        => lifecycle.CreateChangeAsync(request.CompanyId, request.MembershipId, request.Input, cancellationToken);
}
