using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;

public sealed class ChangeCompanyStatusCommandHandler(CompanySuspensionService companies) : IRequestHandler<ChangeCompanyStatusCommand, Company>
{
    public Task<Company> Handle(ChangeCompanyStatusCommand request, CancellationToken cancellationToken) => request.Restore
        ? companies.RestoreAsync(request.CompanyId, request.Input, cancellationToken)
        : companies.SuspendAsync(request.CompanyId, request.Input, cancellationToken);
}
