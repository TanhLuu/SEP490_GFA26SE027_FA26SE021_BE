using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet;
public sealed class MemberGetQueryHandler(ICompanyDataStore store, IBusinessActor actor, ICompanyOwnerLookup owners, IDocumentStorage storage, MediatR.ISender mediator) : MemberProfileContext(store, actor, owners, storage, mediator), IRequestHandler<MemberGetQuery, MemberProfile>
{
    public async Task<MemberProfile> Handle(MemberGetQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var id = request.id;
        var member = await MemberAsync(tenant, id, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == member.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        var links = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == company.CompanyId, ct);
        var ids = links.Select(x => x.IndustryId).ToArray();
        var industries = await store.ListAsync<Industry>(x => ids.Contains(x.IndustryId), ct);
        var registration = await ApprovedBusinessProfile.ViewAsync(store, company.CompanyId, ct);
        var accounts = await owners.LookupAsync(tenant, [company.CompanyId], ct);
        return new(new(company.CompanyId, company.DisplayName, company.LegalName, company.TaxId, company.Description, company.LogoObjectKey, company.Email, company.Phone, company.Address, industries.OrderBy(x => x.Name).Select(x => new IndustryView(x.IndustryId, x.Code, x.Name)).ToArray()), accounts.Select(x => new MemberAccount(x.DisplayName, x.Email, x.Phone)).ToArray(), registration);
    }
}
