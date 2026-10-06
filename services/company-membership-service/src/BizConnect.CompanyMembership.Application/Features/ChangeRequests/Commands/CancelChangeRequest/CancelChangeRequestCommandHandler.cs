using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Commands.CancelChangeRequest;

public sealed class CancelChangeRequestCommandHandler(MembershipLifecycleService lifecycle) : IRequestHandler<CancelChangeRequestCommand, MembershipChangeRequest>
{
    public Task<MembershipChangeRequest> Handle(CancelChangeRequestCommand request, CancellationToken cancellationToken)
        => lifecycle.CancelChangeAsync(request.CompanyId, request.MembershipId, request.RequestId, request.Input, cancellationToken);
}
