using System.Globalization;
using System.Text;
using BizConnect.PlatformTenant.Application.Common;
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

    private static string Fold(string text) => new string(text.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray())
        .Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant().Trim();
}
