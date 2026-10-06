using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;

public sealed class RejectApplicationCommandHandler(MembershipApplicationService applications) : IRequestHandler<RejectApplicationCommand, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(RejectApplicationCommand request, CancellationToken cancellationToken)
        => applications.RejectAsync(request.TenantId, request.ApplicationId, request.Input, cancellationToken);
}
