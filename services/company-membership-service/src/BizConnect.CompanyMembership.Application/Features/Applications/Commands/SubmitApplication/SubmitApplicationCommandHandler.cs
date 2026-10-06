using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;

public sealed class SubmitApplicationCommandHandler(MembershipApplicationService applications) : IRequestHandler<SubmitApplicationCommand, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(SubmitApplicationCommand request, CancellationToken cancellationToken)
        => applications.SubmitAsync(request.ApplicationId, request.Input, request.Resubmit, cancellationToken);
}
