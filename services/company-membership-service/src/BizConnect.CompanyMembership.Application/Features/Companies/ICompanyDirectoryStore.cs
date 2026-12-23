using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public interface ICompanyDirectoryStore
{
    Task<IReadOnlyList<CompanyName>> VerifiedCompanyNamesAsync(IReadOnlyList<Guid> ids, CancellationToken ct);
    /// <summary>Verified companies whose name contains the text, ignoring case and Vietnamese accents.</summary>
    Task<IReadOnlyList<Guid>> SearchVerifiedCompanyIdsAsync(string search, int limit, CancellationToken ct);
    Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct);
}
