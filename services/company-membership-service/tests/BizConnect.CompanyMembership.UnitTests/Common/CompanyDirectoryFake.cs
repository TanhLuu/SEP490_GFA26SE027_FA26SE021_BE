using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeCompanyDirectory(FakeCompanyStore store) : ICompanyDirectoryStore
{
    public Task<IReadOnlyList<CompanyName>> VerifiedCompanyNamesAsync(IReadOnlyList<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CompanyName>>(store.Rows<Company>()
            .Where(company => ids.Contains(company.CompanyId) && company.VerifiedAt != null)
            .Select(company => new CompanyName(company.CompanyId, string.IsNullOrWhiteSpace(company.DisplayName) ? company.LegalName : company.DisplayName)).ToArray());
    public Task<IReadOnlyList<Guid>> SearchVerifiedCompanyIdsAsync(string search, int limit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(store.Rows<Company>()
            .Where(company => company.VerifiedAt != null && (company.LegalName + " " + company.DisplayName).Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(company => company.CompanyId).Take(limit).ToArray());
    public List<(CompanyStatus? Status,string? Search,int Page,int Size)> Calls { get; } = [];
    public Exception? Failure { get; set; }
    public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status,string? search,int page,int size,CancellationToken ct)
    {
        Calls.Add((status,search,page,size)); if(Failure is not null) throw Failure;
        var term=search?.Trim() ?? "";
        var rows=store.Rows<Company>().Where(c=>c.VerifiedAt is not null && (status is null || c.Status==status) && (term=="" || c.TaxId==term || c.LegalName.Contains(term,StringComparison.OrdinalIgnoreCase) || c.DisplayName.Contains(term,StringComparison.OrdinalIgnoreCase))).OrderByDescending(c=>c.VerifiedAt).ThenBy(c=>c.CompanyId.ToString("D"),StringComparer.Ordinal).ToArray();
        var items=rows.Skip((page-1)*size).Take(size).Select(c=>new AdminCompanyItem(c.CompanyId,c.TaxId,c.LegalName,c.DisplayName,c.Status,c.VerifiedAt,c.CreatedAt,store.Rows<Membership>().Count(m=>m.CompanyId==c.CompanyId && m.Status==MembershipStatus.ACTIVE))).ToArray();
        return Task.FromResult(new AdminCompanyPage(items,page,size,rows.Length));
    }
    public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search,int page,int size,CancellationToken ct)
    {
        if(Failure is not null) throw Failure;
        return Task.FromResult<IReadOnlyList<Industry>>(store.Rows<Industry>().Where(x=>x.Status==ActiveStatus.ACTIVE && (string.IsNullOrWhiteSpace(search) || x.Name.Contains(search,StringComparison.OrdinalIgnoreCase) || x.Code.Contains(search,StringComparison.OrdinalIgnoreCase))).OrderBy(x=>x.Code,StringComparer.Ordinal).ThenBy(x=>x.IndustryId.ToString("D"),StringComparer.Ordinal).Skip((page-1)*size).Take(size).ToArray());
    }
}
