using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveCompanyContact;

public sealed class SaveCompanyContactCommandHandler(CompanyProfileService profiles) : IRequestHandler<SaveCompanyContactCommand, CompanyContact>
{
    public Task<CompanyContact> Handle(SaveCompanyContactCommand request, CancellationToken cancellationToken)
        => profiles.ContactAsync(request.CompanyId, request.ContactId, request.Input, cancellationToken);
}
