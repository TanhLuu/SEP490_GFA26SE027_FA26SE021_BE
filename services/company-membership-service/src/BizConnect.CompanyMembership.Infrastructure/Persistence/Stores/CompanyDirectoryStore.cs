using System.Data;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;

/// <summary>Runs in the request's association scope held by <see cref="CompanyStore"/>.</summary>
public sealed class CompanyDirectoryStore(CompanyMembershipDbContext db, CompanyStore scope) : ICompanyDirectoryStore
{
    public async Task<IReadOnlyList<CompanyName>> VerifiedCompanyNamesAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        // Project only public name fields: no personal-data decryption or tenant fan-out.
        var names = await db.Companies.AsNoTracking().Where(company => ids.Contains(company.CompanyId) && company.VerifiedAt != null)
            .Select(company => new { company.CompanyId, company.DisplayName, company.LegalName }).ToArrayAsync(ct);
        return names.Select(company => new CompanyName(company.CompanyId,
            string.IsNullOrWhiteSpace(company.DisplayName) ? company.LegalName : company.DisplayName)).ToArray();
    }

    public async Task<IReadOnlyList<Guid>> SearchVerifiedCompanyIdsAsync(string search, int limit, CancellationToken ct)
    {
        // Same accent folding as the association search; PostgreSQL's built-in normalization needs no extension.
        var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        return await db.Database.SqlQuery<Guid>($"""
            SELECT company_id AS "Value" FROM public."Company"
            WHERE verified_at IS NOT NULL
              AND lower(replace(replace(regexp_replace(normalize(legal_name || ' ' || coalesce(display_name, ''), NFD), U&'[\0300-\036f]', '', 'g'), 'đ', 'd'), 'Đ', 'D'))
                  LIKE lower(replace(replace(regexp_replace(normalize({pattern}, NFD), U&'[\0300-\036f]', '', 'g'), 'đ', 'd'), 'Đ', 'D')) ESCAPE '\'
            ORDER BY company_id LIMIT {limit}
            """).ToArrayAsync(ct);
    }

    public async Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Companies.AsNoTracking().Where(x => x.VerifiedAt != null);
        if (status is not null)
            query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            var taxIndex = CompanyPersonalData.SearchIndex(search);
            query = query.Where(c => EF.Property<string>(c, CompanyPersonalData.TaxIdIndex) == taxIndex || EF.Functions.ILike(c.LegalName, pattern, "\\") || EF.Functions.ILike(c.DisplayName, pattern, "\\"));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.VerifiedAt).ThenBy(x => x.CompanyId).Skip((page - 1) * pageSize).Take(pageSize).Select(c => new AdminCompanyItem(c.CompanyId, c.TaxId, c.LegalName, c.DisplayName, c.Status, c.VerifiedAt, c.CreatedAt, 0)).ToArrayAsync(ct);
        // Active memberships live with each association; count them where they are.
        var ids = items.Select(x => x.CompanyId).ToArray();
        var counts = new Dictionary<Guid, int>();
        async Task CountActiveAsync()
        {
            foreach (var row in await db.Memberships.AsNoTracking().Where(m => ids.Contains(m.CompanyId) && m.Status == MembershipStatus.ACTIVE).GroupBy(m => m.CompanyId).Select(g => new { g.Key, Count = g.Count() }).ToArrayAsync(ct))
                counts[row.Key] = counts.GetValueOrDefault(row.Key) + row.Count;
        }

        if (scope.Unscoped)
            foreach (var tenant in await scope.TenantsAsync(ids, ct))
                using (TenantData.ForTenant(tenant))
                    await CountActiveAsync();
        else
            await CountActiveAsync();
        return new(items.Select(x => x with { ActiveMemberships = counts.GetValueOrDefault(x.CompanyId) }).ToArray(), page, pageSize, total);
    }

    public async Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Industries.AsNoTracking().Where(x => x.Status == ActiveStatus.ACTIVE);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x => x.Name.ToLower().Contains(search.ToLower()) || x.Code.ToLower().Contains(search.ToLower()));
        return await query.OrderBy(x => x.Code).ThenBy(x => x.IndustryId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
    }

}
