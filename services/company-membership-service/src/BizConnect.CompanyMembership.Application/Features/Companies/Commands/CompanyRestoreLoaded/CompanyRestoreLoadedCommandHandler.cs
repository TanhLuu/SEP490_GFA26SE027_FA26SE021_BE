using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestoreLoaded;
public sealed class CompanyRestoreLoadedCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender billing, MediatR.ISender mediator) : CompanySuspensionContext(store, actor, clock, billing, mediator), IRequestHandler<CompanyRestoreLoadedCommand>
{
    public async Task Handle(CompanyRestoreLoadedCommand request, CancellationToken ct)
    {
        var company = request.company;
        var reason = request.reason;
        Rules.Require(company.Status == CompanyStatus.SUSPENDED, 409, "INVALID_COMPANY_TRANSITION");
        Apply(company, CompanyStatus.ACTIVE, reason);
        // Only local changes are committed here. Billing reads the committed company status for new payments.
        await billing.Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusActivateDeferred.BillingStatusActivateDeferredCommand(company.CompanyId), ct);
    }
}
