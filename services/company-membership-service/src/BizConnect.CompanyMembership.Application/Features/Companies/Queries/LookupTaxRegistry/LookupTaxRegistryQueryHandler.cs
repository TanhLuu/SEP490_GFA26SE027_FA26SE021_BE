using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.LookupTaxRegistry;
/// <summary>Lets the platform compare a declared tax ID with the tax authority's record. Advisory only: reviews never
/// depend on it, and stored IDs that predate the check-digit rule can still be looked up.</summary>
public sealed class LookupTaxRegistryQueryHandler(ITaxRegistry registry, IBusinessActor actor) : IRequestHandler<LookupTaxRegistryQuery, TaxRegistryLookup>
{
    public async Task<TaxRegistryLookup> Handle(LookupTaxRegistryQuery request, CancellationToken cancellationToken)
    {
        await actor.SuperAdminAsync(cancellationToken);
        var taxId = CompanyProfileRules.TaxId(request.TaxId ?? "");
        Rules.Require(CompanyProfileRules.TaxIdFormat(taxId), 400, "COMPANY_TAX_ID_INVALID");
        var record = await registry.FindAsync(taxId, cancellationToken);
        return new(taxId, record is not null, record);
    }
}
