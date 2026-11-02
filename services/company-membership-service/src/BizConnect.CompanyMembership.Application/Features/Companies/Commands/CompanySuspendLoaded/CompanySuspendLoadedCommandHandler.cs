using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanySuspendLoaded;
public sealed class CompanySuspendLoadedCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender billing, MediatR.ISender mediator) : CompanySuspensionContext(store, actor, clock, billing, mediator), IRequestHandler<CompanySuspendLoadedCommand>
{
    public Task Handle(CompanySuspendLoadedCommand request, CancellationToken ct)
    {
        var company = request.company;
        var reason = request.reason;
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "INVALID_COMPANY_TRANSITION");
        Apply(company, CompanyStatus.SUSPENDED, reason);
        return Task.CompletedTask;
    }
}
