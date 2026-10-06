using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;

public sealed class UpdateCompanyProfileCommandHandler(CompanyProfileService profiles) : IRequestHandler<UpdateCompanyProfileCommand, Company>
{
    public Task<Company> Handle(UpdateCompanyProfileCommand request, CancellationToken cancellationToken)
        => profiles.UpdateAsync(request.CompanyId, request.Input, cancellationToken);
}
