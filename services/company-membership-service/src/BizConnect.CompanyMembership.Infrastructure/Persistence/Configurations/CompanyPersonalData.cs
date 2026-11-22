using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

/// <summary>Purposes (key binding) of the company's encrypted columns, and the tax id's blind index (duplicate check and
/// exact search; a tax id can no longer be searched by part).</summary>
public static class CompanyPersonalData
{
    public const string TaxId = "company.tax_id", Email = "company.email", Phone = "company.phone";
    public const string TaxIdIndex = "TaxIdIndex";
    public static string Index(string normalizedTaxId) => PersonalData.Index(TaxId, normalizedTaxId);
}
