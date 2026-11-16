using System.Text.RegularExpressions;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

internal static class MembershipReferenceData
{
    public static void Columns<T>(EntityTypeBuilder<T> b)
        where T : class
    {
        foreach (var property in b.Metadata.GetProperties())
            property.SetColumnName(Regex.Replace(property.Name, "(?<!^)([A-Z])", "_$1").ToLowerInvariant());
    }
}
