using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RespondRequirement;

public sealed class RespondRequirementCommandHandler(MembershipApplicationService applications) : IRequestHandler<RespondRequirementCommand, MembershipApplicationRequirement>
{
    public Task<MembershipApplicationRequirement> Handle(RespondRequirementCommand request, CancellationToken cancellationToken)
        => applications.RespondRequirementAsync(request.ApplicationId, request.ApplicationRequirementId, request.Input, cancellationToken);
}
