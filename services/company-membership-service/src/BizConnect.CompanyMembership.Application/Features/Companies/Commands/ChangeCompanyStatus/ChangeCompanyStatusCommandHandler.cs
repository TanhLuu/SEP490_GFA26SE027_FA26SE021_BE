using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;
public sealed class ChangeCompanyStatusCommandHandler(MediatR.ISender companies) : IRequestHandler<ChangeCompanyStatusCommand, Company>
{
    public Task<Company> Handle(ChangeCompanyStatusCommand request, CancellationToken cancellationToken) => request.Restore ? companies.Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestore.CompanyRestoreCommand(request.CompanyId, request.Input), cancellationToken) : companies.Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanySuspend.CompanySuspendCommand(request.CompanyId, request.Input), cancellationToken);
}
