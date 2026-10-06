using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Commands.ReviewChangeRequest;

public sealed class ReviewChangeRequestCommandHandler(MembershipLifecycleService lifecycle) : IRequestHandler<ReviewChangeRequestCommand, MembershipChangeRequest>
{
    public Task<MembershipChangeRequest> Handle(ReviewChangeRequestCommand request, CancellationToken cancellationToken)
        => lifecycle.ReviewAsync(request.TenantId, request.MembershipId, request.RequestId, request.Approve, request.Input, cancellationToken);
}
