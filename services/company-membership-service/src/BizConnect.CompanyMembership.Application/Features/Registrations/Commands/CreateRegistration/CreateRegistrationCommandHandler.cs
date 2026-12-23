using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;
public sealed class CreateRegistrationCommandHandler(RegistrationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, IRegistrationStore registrationStore) : IRequestHandler<CreateRegistrationCommand, RegistrationView>
{
    public async Task<RegistrationView> Handle(CreateRegistrationCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var ct = cancellationToken;
        await actor.ApplicantAsync(ct);
        // IAM keeps one active authority per account: an approved registration could never make an
        // existing company owner the owner of a second company, so the registration is refused up front.
        Rules.Require(!await actor.OwnsCompanyAsync(ct), 409, "ACCOUNT_ALREADY_OWNS_COMPANY");
        // Share the catalog lock with industry updates; the applicant unique index also guards duplicate companies.
        return await store.SerializedAsync(IndustryCatalogActions.LockId, async () =>
        {
            Rules.Require(await queries.CountAsync<BusinessRegistration>(x => x.ApplicantAccountId == actor.AccountId && x.Status != BusinessRegistrationStatus.CANCELLED, ct) == 0, 409, "REGISTRATION_ALREADY_EXISTS");
            CompanyProfileRules.Validate(input, clock);
            var taxId = CompanyProfileRules.TaxId(input.TaxId);
            CompanyProfileRules.RequireIssuableTaxId(taxId);
            // Told now rather than at submission; the draft itself does not hold the tax ID.
            Rules.Require(!await registrationStore.TaxIdInUseAsync(taxId, null, ct), 409, "COMPANY_TAX_ID_IN_USE");
            var now = clock.GetUtcNow();
            var company = new Company
            {
                CompanyId = Guid.NewGuid(),
                TaxId = taxId,
                LegalName = input.LegalName.Trim(),
                TaxIdReserved = false,
                Status = CompanyStatus.PENDING_VERIFICATION,
                CreatedAt = now,
                UpdatedAt = now
            };
            RegistrationActions.Apply(company, input);
            await actions.ApplyIndustriesAsync(company.CompanyId, input.IndustryIds, ct);
            var registration = new BusinessRegistration
            {
                RegistrationId = Guid.NewGuid(),
                CompanyId = company.CompanyId,
                ApplicantAccountId = actor.AccountId,
                Status = BusinessRegistrationStatus.DRAFT,
                CreatedAt = now,
                UpdatedAt = now
            };
            store.Add(company);
            store.Add(registration);
            await store.SaveAsync(ct);
            return await actions.ViewAsync(registration, company, ct);
        }, ct);
    }
}
