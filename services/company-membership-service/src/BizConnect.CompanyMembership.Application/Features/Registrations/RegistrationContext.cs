using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
public abstract class RegistrationContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly IDocumentStorage storage = storage;
    protected readonly ICompanyQueryStore queries = queries;
    protected readonly IRegistrationStore registrationStore = registrationStore;
    protected readonly MediatR.ISender mediator = mediator;
    protected async Task<BusinessRegistration> LoadAsync(Guid id, bool admin, CancellationToken ct)
    {
        if (admin)
            await actor.SuperAdminAsync(ct);
        else
            await actor.ApplicantAsync(ct);
        var registration = await store.FindAsync<BusinessRegistration>(x => x.RegistrationId == id, ct) ?? throw new BusinessException(404, "REGISTRATION_NOT_FOUND");
        Rules.Require(admin || registration.ApplicantAccountId == actor.AccountId, 403, "REGISTRATION_OWNER_REQUIRED");
        return registration;
    }

    protected async Task<Company> CompanyAsync(BusinessRegistration registration, CancellationToken ct) => await store.FindAsync<Company>(x => x.CompanyId == registration.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    protected async Task<RegistrationView> ViewAsync(BusinessRegistration registration, Company company, CancellationToken ct)
    {
        var links = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == company.CompanyId, ct);
        var ids = links.Select(x => x.IndustryId).ToArray();
        var industries = await store.ListAsync<Industry>(x => ids.Contains(x.IndustryId), ct);
        return new(registration, company, industries.OrderBy(x => x.Name).Select(x => new IndustryView(x.IndustryId, x.Code, x.Name)).ToArray(), registration.Status == BusinessRegistrationStatus.APPROVED ? null : await DocumentEvidence.ChecklistAsync(store, registration.RegistrationId, ct));
    }

    protected async Task<bool> ApplyIndustriesAsync(Guid companyId, Guid[]? ids, CancellationToken ct)
    {
        // Null preserves selections for older clients; an explicit empty list removes them.
        if (ids is null)
            return false;
        Rules.Require(ids.Length <= 20 && ids.All(x => x != Guid.Empty) && ids.Distinct().Count() == ids.Length, 400, "INVALID_INDUSTRY_SELECTION");
        var current = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == companyId, ct);
        var added = ids.Except(current.Select(x => x.IndustryId)).ToArray();
        var available = await store.ListAsync<Industry>(x => added.Contains(x.IndustryId) && x.Status == ActiveStatus.ACTIVE, ct);
        Rules.Require(available.Count == added.Length, 409, "INDUSTRY_NOT_ACTIVE");
        var removed = current.Where(x => !ids.Contains(x.IndustryId)).ToArray();
        foreach (var link in removed)
            store.Remove(link);
        foreach (var industryId in added)
            store.Add(new CompanyIndustry { CompanyId = companyId, IndustryId = industryId });
        return added.Length != 0 || removed.Length != 0;
    }

    protected static bool Changed(Company company, RegistrationInput input) => company.TaxId != CompanyProfileRules.TaxId(input.TaxId) || company.LegalName != input.LegalName.Trim() || company.DisplayName != input.DisplayName.Trim() || company.FoundedDate != input.FoundedDate || company.Description != Clean(input.Description) || company.LogoObjectKey != Clean(input.LogoObjectKey) || company.Email != Clean(input.Email) || company.Phone != CompanyProfileRules.PhoneNumber(input.Phone) || company.Address != Clean(input.Address);
    protected static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    internal static void Apply(Company company, ProfileFields input)
    {
        company.DisplayName = input.DisplayName.Trim();
        company.FoundedDate = input.FoundedDate;
        company.Description = Clean(input.Description);
        company.LogoObjectKey = Clean(input.LogoObjectKey);
        company.Email = Clean(input.Email);
        company.Phone = CompanyProfileRules.PhoneNumber(input.Phone);
        company.Address = Clean(input.Address);
    }
}
