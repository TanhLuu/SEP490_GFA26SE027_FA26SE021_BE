using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RequestMoreInformation;

public sealed class RequestMoreInformationCommandHandler(MembershipApplicationService applications) : IRequestHandler<RequestMoreInformationCommand, MembershipInformationRequest>
{
    public Task<MembershipInformationRequest> Handle(RequestMoreInformationCommand request, CancellationToken cancellationToken)
        => applications.MoreInfoAsync(request.TenantId, request.ApplicationId, request.Input, cancellationToken);
}
