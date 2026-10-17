using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;

public sealed class UpdatePublicProfileSettingsCommandHandler(CompanyProfileService profiles) : IRequestHandler<UpdatePublicProfileSettingsCommand, Company>
{
    public Task<Company> Handle(UpdatePublicProfileSettingsCommand request, CancellationToken cancellationToken)
        => profiles.UpdatePublicSettingsAsync(request.CompanyId, request.Input, cancellationToken);
}
