using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;
public sealed class ChangeCompanyStatusCommandHandler(CompanySuspensionActions companySuspensionActions) : IRequestHandler<ChangeCompanyStatusCommand, CompanyView>
{
    public async Task<CompanyView> Handle(ChangeCompanyStatusCommand request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return CompanyView.From(r);
    }

    private Task<Company> HandleCoreAsync(ChangeCompanyStatusCommand request, CancellationToken cancellationToken) => request.Restore ? companySuspensionActions.CompanyRestoreAsync(request.CompanyId, request.Input, cancellationToken) : companySuspensionActions.CompanySuspendAsync(request.CompanyId, request.Input, cancellationToken);
}
