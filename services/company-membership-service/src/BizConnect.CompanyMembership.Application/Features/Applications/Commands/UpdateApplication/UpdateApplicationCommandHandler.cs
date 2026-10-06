using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.UpdateApplication;

public sealed class UpdateApplicationCommandHandler(MembershipApplicationService applications) : IRequestHandler<UpdateApplicationCommand, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(UpdateApplicationCommand request, CancellationToken cancellationToken)
        => applications.UpdateAsync(request.ApplicationId, request.Input, cancellationToken);
}
