using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;
public sealed class EditRegistrationCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<EditRegistrationCommand, RegistrationView>
{
    public async Task<RegistrationView> Handle(EditRegistrationCommand request, CancellationToken cancellationToken)
    {
        var id = request.RegistrationId;
        var input = request.Input;
        var ct = cancellationToken;
        return await store.SerializedAsync(IndustryCatalogContext.LockId, async () =>
        {
            var registration = await LoadAsync(id, false, ct);
            Rules.Version(registration.Version, input.Version);
            Rules.Require(Rules.Editable(registration.Status), 409, "REGISTRATION_NOT_EDITABLE");
            var company = await CompanyAsync(registration, ct);
            Rules.Version(company.Version, input.CompanyVersion);
            Rules.Require(company.Status == CompanyStatus.PENDING_VERIFICATION, 409, "LEGAL_IDENTITY_LOCKED");
            CompanyProfileRules.Validate(input, clock);
            var taxId = CompanyProfileRules.TaxId(input.TaxId);
            Rules.Require(!await registrationStore.TaxIdInUseAsync(taxId, company.CompanyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
            // A no-op save must not qualify as a correction after a review decision.
            var industryChanged = await ApplyIndustriesAsync(company.CompanyId, input.IndustryIds, ct);
            if (!Changed(company, input) && !industryChanged)
                return await ViewAsync(registration, company, ct);
            company.TaxId = taxId;
            company.LegalName = input.LegalName.Trim();
            Apply(company, input);
            company.UpdatedAt = registration.UpdatedAt = clock.GetUtcNow();
            store.Touch(company);
            store.Touch(registration);
            await store.SaveAsync(ct);
            return await ViewAsync(registration, company, ct);
        }, ct);
    }
}
