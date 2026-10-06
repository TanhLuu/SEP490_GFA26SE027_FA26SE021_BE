using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.DeleteCompanyContact;

public sealed class DeleteCompanyContactCommandHandler(CompanyProfileService profiles) : IRequestHandler<DeleteCompanyContactCommand, bool>
{
    public Task<bool> Handle(DeleteCompanyContactCommand request, CancellationToken cancellationToken)
        => profiles.DeleteContactAsync(request.CompanyId, request.ContactId, request.Input, cancellationToken);
}
