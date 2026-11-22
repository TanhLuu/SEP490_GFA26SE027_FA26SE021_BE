using System.Globalization;
using System.Text;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;

public sealed partial class TenantStore
{
    public async Task<IReadOnlyList<Guid>> SearchIdsAsync(string search, CancellationToken ct)
    {
        var term = Fold(search);
        Guid[] ids;
        if (dbContext.Database.IsNpgsql())
        {
            // PostgreSQL's built-in Unicode normalization requires no extension or schema migration.
            var pattern = "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            ids = await dbContext.Database.SqlQuery<Guid>($"""
                SELECT tenant_id AS "Value" FROM public.tenants
                WHERE lower(replace(replace(regexp_replace(normalize(legal_name, NFD), U&'[\0300-\036f]', '', 'g'), 'đ', 'd'), 'Đ', 'D')) LIKE {pattern} ESCAPE '\'
                   OR lower(replace(replace(regexp_replace(normalize(tenant_code, NFD), U&'[\0300-\036f]', '', 'g'), 'đ', 'd'), 'Đ', 'D')) LIKE {pattern} ESCAPE '\'
                ORDER BY tenant_id LIMIT 10001
                """).ToArrayAsync(ct);
        }
        else
        {
            var names = await dbContext.Tenants.AsNoTracking().Select(t => new { t.TenantId, t.LegalName, t.TenantCode }).ToArrayAsync(ct);
            ids = names.Where(t => Fold(t.LegalName).Contains(term) || Fold(t.TenantCode).Contains(term))
                .Select(t => t.TenantId).Order().Take(10001).ToArray();
        }
        if (ids.Length > 10000) throw new ApplicationValidationException("Too many matching associations; use a more specific search.");
        return ids;
    }

    public async Task<(IReadOnlyList<TenantListItem> Items, int TotalCount)> GetListAsync(string? search, IReadOnlyCollection<Domain.Enums.TenantStatus> statuses, int page, int pageSize, CancellationToken ct)
    {
        var query = dbContext.Tenants.AsNoTracking().Where(t => statuses.Contains(t.Status));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var ids = await SearchIdsAsync(search, ct);
            query = query.Where(t => ids.Contains(t.TenantId));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.TenantCode).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(t => new TenantListItem(t.TenantId, t.TenantCode, t.LegalName, t.Status)).ToArrayAsync(ct);
        return (items, total);
    }

    private static string Fold(string text) => new string(text.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray())
        .Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant().Trim();
}
