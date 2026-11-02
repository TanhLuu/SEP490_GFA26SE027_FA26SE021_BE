using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;
public sealed class CreateRegistrationCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<CreateRegistrationCommand, RegistrationView>
{
    public async Task<RegistrationView> Handle(CreateRegistrationCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var ct = cancellationToken;
        await actor.ApplicantAsync(ct);
        // Share the catalog lock with industry updates; the applicant unique index also guards duplicate companies.
        return await store.SerializedAsync(IndustryCatalogContext.LockId, async () =>
        {
            Rules.Require(await queries.CountAsync<BusinessRegistration>(x => x.ApplicantAccountId == actor.AccountId, ct) == 0, 409, "REGISTRATION_ALREADY_EXISTS");
            CompanyProfileRules.Validate(input, clock);
            var taxId = CompanyProfileRules.TaxId(input.TaxId);
            Rules.Require(!await registrationStore.TaxIdInUseAsync(taxId, null, ct), 409, "COMPANY_TAX_ID_IN_USE");
            var now = clock.GetUtcNow();
            var company = new Company
            {
                CompanyId = Guid.NewGuid(),
                TaxId = taxId,
                LegalName = input.LegalName.Trim(),
                Status = CompanyStatus.PENDING_VERIFICATION,
                CreatedAt = now,
                UpdatedAt = now
            };
            Apply(company, input);
            await ApplyIndustriesAsync(company.CompanyId, input.IndustryIds, ct);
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
            return await ViewAsync(registration, company, ct);
        }, ct);
    }
}
