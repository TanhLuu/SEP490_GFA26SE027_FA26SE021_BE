using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ArchiveCompanyCapability;

public sealed class ArchiveCompanyCapabilityCommandHandler(CompanyProfileService profiles) : IRequestHandler<ArchiveCompanyCapabilityCommand, CompanyCapability>
{
    public Task<CompanyCapability> Handle(ArchiveCompanyCapabilityCommand request, CancellationToken cancellationToken)
        => profiles.ArchiveCapabilityAsync(request.CompanyId, request.CapabilityId, request.Input, cancellationToken);
}
