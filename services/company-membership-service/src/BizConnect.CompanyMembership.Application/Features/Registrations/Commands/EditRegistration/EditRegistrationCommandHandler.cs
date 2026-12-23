using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;
public sealed class EditRegistrationCommandHandler(RegistrationActions actions, ICompanyDataStore store, TimeProvider clock, IRegistrationStore registrationStore) : IRequestHandler<EditRegistrationCommand, RegistrationView>
{
    public async Task<RegistrationView> Handle(EditRegistrationCommand request, CancellationToken cancellationToken)
    {
        var id = request.RegistrationId;
        var input = request.Input;
        var ct = cancellationToken;
        return await store.SerializedAsync(IndustryCatalogActions.LockId, async () =>
        {
            var registration = await actions.LoadAsync(id, false, ct);
            Rules.Version(registration.Version, input.Version);
            Rules.Require(BusinessRegistrationRules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
            var company = await actions.CompanyAsync(registration, ct);
            Rules.Version(company.Version, input.CompanyVersion);
            Rules.Require(company.Status == CompanyStatus.PENDING_VERIFICATION, 409, "LEGAL_IDENTITY_LOCKED");
            CompanyProfileRules.Validate(input, clock);
            var taxId = CompanyProfileRules.TaxId(input.TaxId);
            // A draft whose tax ID was taken meanwhile can still be edited; submitting it is what fails.
            if (taxId != company.TaxId)
            {
                CompanyProfileRules.RequireIssuableTaxId(taxId);
                Rules.Require(!await registrationStore.TaxIdInUseAsync(taxId, company.CompanyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
            }

            // A no-op save must not qualify as a correction after a review decision.
            var industryChanged = await actions.ApplyIndustriesAsync(company.CompanyId, input.IndustryIds, ct);
            if (!RegistrationActions.Changed(company, input) && !industryChanged)
                return await actions.ViewAsync(registration, company, ct);
            company.TaxId = taxId;
            company.LegalName = input.LegalName.Trim();
            RegistrationActions.Apply(company, input);
            company.UpdatedAt = registration.UpdatedAt = clock.GetUtcNow();
            store.Touch(company);
            store.Touch(registration);
            await store.SaveAsync(ct);
            return await actions.ViewAsync(registration, company, ct);
        }, ct);
    }
}
