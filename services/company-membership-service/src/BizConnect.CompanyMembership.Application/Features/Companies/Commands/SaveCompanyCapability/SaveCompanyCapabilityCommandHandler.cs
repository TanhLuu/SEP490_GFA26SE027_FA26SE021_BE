using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveCompanyCapability;

public sealed class SaveCompanyCapabilityCommandHandler(CompanyProfileService profiles) : IRequestHandler<SaveCompanyCapabilityCommand, CompanyCapability>
{
    public Task<CompanyCapability> Handle(SaveCompanyCapabilityCommand request, CancellationToken cancellationToken)
        => profiles.CapabilityAsync(request.CompanyId, request.CapabilityId, request.Input, cancellationToken);
}
