using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestore;
public sealed class CompanyRestoreCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender billing, MediatR.ISender mediator) : CompanySuspensionContext(store, actor, clock, billing, mediator), IRequestHandler<CompanyRestoreCommand, Company>
{
    public async Task<Company> Handle(CompanyRestoreCommand request, CancellationToken ct)
    {
        var companyId = request.companyId;
        var input = request.input;
        await actor.SuperAdminAsync(ct);
        var reason = Reason(input.Reason);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await LoadAsync(companyId, input, ct);
            await mediator.Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestoreLoaded.CompanyRestoreLoadedCommand(company, reason), ct);
            await store.SaveAsync(ct);
            return company;
        }, ct);
    }
}
