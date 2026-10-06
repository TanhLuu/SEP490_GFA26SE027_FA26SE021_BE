using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;

public sealed class TransitionMembershipCommandHandler(MembershipLifecycleService lifecycle) : IRequestHandler<TransitionMembershipCommand, Membership>
{
    public Task<Membership> Handle(TransitionMembershipCommand request, CancellationToken cancellationToken)
        => lifecycle.TransitionAsync(request.TenantId, request.MembershipId, request.Target, request.Input, cancellationToken);
}
