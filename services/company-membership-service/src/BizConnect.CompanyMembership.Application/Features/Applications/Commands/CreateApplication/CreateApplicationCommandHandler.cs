using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;

public sealed class CreateApplicationCommandHandler(MembershipApplicationService applications) : IRequestHandler<CreateApplicationCommand, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(CreateApplicationCommand request, CancellationToken cancellationToken)
        => applications.CreateAsync(request.CompanyId, request.Input, cancellationToken);
}
